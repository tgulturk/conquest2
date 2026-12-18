using Conquest.Application;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Conquest.Infrastructure.Accounts;

/// <summary>
/// The switches of the bot defences. Starts from the configuration, then follows what the admin set in the panel:
/// read from the database every few seconds, and changed here at once when set from this server.
/// </summary>
internal sealed class RuntimeSettings(IConfiguration configuration) : IRuntimeSettings
{
    internal const string Challenge = "Challenge:Enabled";
    internal const string Decoys = "Decoys:Enabled";

    private volatile bool _challenge = configuration.GetValue(Challenge, true);
    private volatile bool _decoys = configuration.GetValue(Decoys, false);

    public bool ChallengeEnabled => _challenge;
    public bool DecoysEnabled => _decoys;

    internal async Task RefreshAsync(ConquestDbContext db, CancellationToken cancellationToken)
    {
        var rows = await db.AppSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        Apply(rows);
    }

    internal void Apply(IReadOnlyDictionary<string, string> rows)
    {
        if (rows.TryGetValue(Challenge, out var challenge) && bool.TryParse(challenge, out var c))
        {
            _challenge = c;
        }

        if (rows.TryGetValue(Decoys, out var decoys) && bool.TryParse(decoys, out var d))
        {
            _decoys = d;
        }
    }
}
