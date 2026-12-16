using System.Net;
using Conquest.Application;
using Conquest.Infrastructure.Email;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Options;

namespace Conquest.Infrastructure.Push;

internal sealed class WebPushTransport(IOptions<EmailOptions> site) : IPushTransport
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
    })
    { Timeout = TimeSpan.FromSeconds(10) };

    public async Task<bool> SendAsync(
        PushTarget target, string payload, PushKeyPair keys, CancellationToken cancellationToken)
    {
        var subscription = new Lib.Net.Http.WebPush.PushSubscription { Endpoint = target.Endpoint };
        subscription.SetKey(PushEncryptionKeyName.P256DH, target.P256dh);
        subscription.SetKey(PushEncryptionKeyName.Auth, target.Auth);

        using var vapid = new VapidAuthentication(keys.PublicKey, keys.PrivateKey)
        {
            // Push services want a way to reach the sender; Apple refuses localhost.
            Subject = site.Value.PublicUrl is { } url && url.StartsWith("https://", StringComparison.Ordinal)
                ? url
                : "https://example.com",
        };

        try
        {
            await new PushServiceClient(Http).RequestPushMessageDeliveryAsync(
                subscription,
                new PushMessage(payload) { TimeToLive = 3600, Urgency = PushMessageUrgency.High },
                vapid,
                cancellationToken);
            return true;
        }
        catch (PushServiceClientException exception)
            when (exception.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return false;
        }
    }
}
