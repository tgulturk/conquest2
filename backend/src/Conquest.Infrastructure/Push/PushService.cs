using System.Buffers.Text;
using System.Security.Cryptography;
using Conquest.Application;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Push;

internal sealed class PushService(ConquestDbContext db, TimeProvider time) : IPushService
{
    private const int MaxPerPlayer = 10;

    // The server posts to the endpoint, so a player must not be able to name any address they like.
    private static readonly string[] PushHosts =
        ["fcm.googleapis.com", ".push.apple.com", ".push.services.mozilla.com", ".notify.windows.com"];

    public async Task<string> PublicKeyAsync(CancellationToken cancellationToken) =>
        (await KeysAsync(db, cancellationToken)).PublicKey;

    internal static async Task<PushKeyPair> KeysAsync(ConquestDbContext db, CancellationToken cancellationToken)
    {
        if (await db.PushKeys.AsNoTracking().SingleOrDefaultAsync(cancellationToken) is { } stored)
        {
            return new PushKeyPair(stored.PublicKey, stored.PrivateKey);
        }

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportParameters(includePrivateParameters: true);
        var publicKey = Base64Url.EncodeToString([0x04, .. parameters.Q.X!, .. parameters.Q.Y!]);
        var privateKey = Base64Url.EncodeToString(parameters.D);

        // Two requests can get here at once: the first insert wins and both read it.
        await db.Database.ExecuteSqlAsync(
            $"""INSERT INTO "PushKeys" ("Id", "PublicKey", "PrivateKey") VALUES (1, {publicKey}, {privateKey}) ON CONFLICT DO NOTHING""",
            cancellationToken);
        var saved = await db.PushKeys.AsNoTracking().SingleAsync(cancellationToken);
        return new PushKeyPair(saved.PublicKey, saved.PrivateKey);
    }

    public async Task<(string? Error, PushKinds Muted)> SubscribeAsync(
        Guid userId, PushTarget target, PushKinds? muted, CancellationToken cancellationToken)
    {
        if (!IsValid(target))
        {
            return ("InvalidSubscription", PushKinds.None);
        }

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "PushSubscriptions" AS s ("UserId", "Endpoint", "P256dh", "Auth", "Muted", "CreatedAt")
            VALUES ({userId}, {target.Endpoint}, {target.P256dh}, {target.Auth}, {(int)(muted ?? PushKinds.None)}, {time.GetUtcNow()})
            ON CONFLICT ("Endpoint") DO UPDATE
            SET "Muted" = CASE WHEN {muted.HasValue} OR s."UserId" <> excluded."UserId" THEN excluded."Muted" ELSE s."Muted" END,
                "UserId" = excluded."UserId", "P256dh" = excluded."P256dh", "Auth" = excluded."Auth", "CreatedAt" = excluded."CreatedAt"
            """,
            cancellationToken);

        var excess = db.PushSubscriptions.Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id).Skip(MaxPerPlayer);
        await excess.ExecuteDeleteAsync(cancellationToken);
        var stored = await db.PushSubscriptions.Where(s => s.Endpoint == target.Endpoint)
            .Select(s => s.Muted).SingleOrDefaultAsync(cancellationToken);
        return (null, stored);
    }

    public Task UnsubscribeAsync(Guid userId, string endpoint, CancellationToken cancellationToken) =>
        db.PushSubscriptions.Where(s => s.UserId == userId && s.Endpoint == endpoint)
            .ExecuteDeleteAsync(cancellationToken);

    private static bool IsValid(PushTarget target) =>
        target.Endpoint.Length <= 2048
        && Uri.TryCreate(target.Endpoint, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0
        && PushHosts.Any(host => host.StartsWith('.') ? uri.Host.EndsWith(host, StringComparison.Ordinal) : uri.Host == host)
        && Base64Url.IsValid(target.P256dh, out var keyLength) && keyLength == 65
        && Base64Url.IsValid(target.Auth, out var authLength) && authLength == 16;
}
