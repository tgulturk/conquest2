using System.Security.Cryptography;

namespace Conquest.Domain;

/// <summary>A made-up attack on its way to a player's village. It is told by the API and never reaches the page.</summary>
/// <param name="Id">Negative, where every real movement's id is positive.</param>
public sealed record DecoyAttack(long Id, string Village, int X, int Y, double SecondsLeft, long Slot);

/// <summary>
/// Bait for programs that play by reading the API instead of the screen. Everything is worked out from the
/// player and the clock, so nothing is stored: the same attack shows on every poll of its window, with its
/// clock counting down, and the same player gets the same places later.
/// </summary>
public static class Decoys
{
    public static readonly TimeSpan Slot = TimeSpan.FromHours(2);
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(150);

    /// <summary>The attack stays on the list until this long before it would arrive, then goes without a report.</summary>
    private const double Lead = 25;

    /// <summary>Inside the map, wherever its edge is: the made-up places must look like places on it.</summary>
    private static readonly int Cells = MapSlots.Cells.Max(cell => Math.Max(cell.X, cell.Y)) + 1;

    /// <summary>A place where a decoy attack lives for hours after it vanished, since a program may remember it.</summary>
    private const int Remembered = 3;

    private static readonly string[] Names =
    [
        "Kızıl Kale", "Karga Tepesi", "Demir Geçit", "Kuzey Nöbeti", "Taşlı Pınar", "Gölge Vadisi", "Yıldız Burcu", "Dikenli Han",
    ];

    public static DecoyAttack? ActiveAttack(Guid player, DateTimeOffset now)
    {
        var (slot, into) = Position(player, "attack", now);
        return into < Window.TotalSeconds ? Describe(player, slot, Window.TotalSeconds + Lead - into) : null;
    }

    /// <summary>Whether the stock told to this player is made up right now.</summary>
    public static bool ResourcesInflated(Guid player, DateTimeOffset now) =>
        Position(player, "resources", now).Into < Window.TotalSeconds;

    /// <summary>
    /// Where the made-up attacks of the last few windows came from. Never a place a village can stand,
    /// so nobody has a reason to send an army or goods there.
    /// </summary>
    public static IReadOnlyList<(int X, int Y)> RecentPlaces(Guid player, DateTimeOffset now)
    {
        var (slot, _) = Position(player, "attack", now);
        return Enumerable.Range(0, Remembered).Select(back => Place(player, slot - back)).ToList();
    }

    private static DecoyAttack Describe(Guid player, long slot, double secondsLeft)
    {
        var (x, y) = Place(player, slot);
        var hash = Hash(player, "name", slot);
        return new DecoyAttack(
            -(long)(1 + hash % 1_000_000_000), Names[(int)(hash % (ulong)Names.Length)], x, y, secondsLeft, slot);
    }

    private static (int X, int Y) Place(Guid player, long slot)
    {
        for (var attempt = 0; ; attempt++)
        {
            var hash = Hash(player, "place" + attempt, slot);
            var cell = ((int)(hash % (ulong)Cells), (int)(hash / (ulong)Cells % (ulong)Cells));
            if (!MapSlots.Cells.Contains(cell) && cell != MapSlots.Obelisk)
            {
                return cell;
            }
        }
    }

    /// <summary>Each player's windows start at their own moment, so they do not all fall at once.</summary>
    private static (long Slot, double Into) Position(Guid player, string what, DateTimeOffset now)
    {
        var length = (long)Slot.TotalSeconds;
        var shifted = now.ToUnixTimeSeconds() + (long)(Hash(player, what, 0) % (ulong)length);
        return (shifted / length, shifted % length + (now.ToUnixTimeMilliseconds() % 1000) / 1000.0);
    }

    private static ulong Hash(Guid player, string what, long number)
    {
        Span<byte> input = stackalloc byte[16 + 8];
        player.TryWriteBytes(input);
        BitConverter.TryWriteBytes(input[16..], number);
        var bytes = SHA256.HashData([.. input, .. System.Text.Encoding.UTF8.GetBytes(what)]);
        return BitConverter.ToUInt64(bytes, 0);
    }
}
