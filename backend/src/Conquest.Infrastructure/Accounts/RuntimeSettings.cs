using Conquest.Domain.Villages;
using Conquest.Application;
using Conquest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Globalization;

namespace Conquest.Infrastructure.Accounts;

/// <summary>
/// The switches of the bot defences. Starts from the configuration, then follows what the admin set in the panel:
/// read from the database every few seconds, and changed here at once when set from this server.
/// </summary>
internal sealed class RuntimeSettings(IConfiguration configuration) : IRuntimeSettings
{
    internal const string Challenge = "Challenge:Enabled";
    internal const string Decoys = "Decoys:Enabled";
    internal const string Trusted = "Bots:Trusted";
    internal const string ExchangeEnabled = "Exchange:Enabled";
    internal const string ExchangeDistance = "Exchange:Distance";
    internal const string ExchangeRate = "Exchange:Rate";
    internal const string ExchangeMinimum = "Exchange:Minimum";

    private volatile bool _challenge = configuration.GetValue(Challenge, true);
    private volatile bool _decoys = configuration.GetValue(Decoys, false);

    private volatile IReadOnlySet<Guid> _trusted = new HashSet<Guid>();
    private volatile ExchangeSettings _exchange = ExchangeSettings.Default;

    public bool ChallengeEnabled => _challenge;
    public bool DecoysEnabled => _decoys;
    public ExchangeSettings Exchange => _exchange;

    /// <summary>Players the admin vouches for: the bot score does not count against them.</summary>
    internal IReadOnlySet<Guid> TrustedPlayers => _trusted;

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

        if (rows.TryGetValue(Trusted, out var trusted))
        {
            _trusted = trusted.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(id => Guid.TryParse(id, out var parsed) ? parsed : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToHashSet();
        }

        var exchange = _exchange;
        if (rows.TryGetValue(ExchangeEnabled, out var enabled) && bool.TryParse(enabled, out var e))
        {
            exchange = exchange with { Enabled = e };
        }

        if (rows.TryGetValue(ExchangeDistance, out var distance)
            && int.TryParse(distance, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dist))
        {
            exchange = exchange with { Distance = dist };
        }

        if (rows.TryGetValue(ExchangeRate, out var rate)
            && double.TryParse(rate, NumberStyles.Float, CultureInfo.InvariantCulture, out var r))
        {
            exchange = exchange with { Rate = r };
        }

        if (rows.TryGetValue(ExchangeMinimum, out var minimum)
            && int.TryParse(minimum, NumberStyles.Integer, CultureInfo.InvariantCulture, out var min))
        {
            exchange = exchange with { Minimum = min };
        }

        // A bad row in the table must not break trading.
        if (exchange.IsValid)
        {
            _exchange = exchange;
        }
    }
}
