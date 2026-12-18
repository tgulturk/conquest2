namespace Conquest.Domain.Villages;

/// <param name="Enabled">Whether the ministry takes orders.</param>
/// <param name="Distance">Fields from every village to the ministry.</param>
/// <param name="Rate">How much has to be given for one of what is wanted.</param>
/// <param name="Minimum">The least that can be asked for.</param>
public sealed record ExchangeSettings(bool Enabled, int Distance, double Rate, int Minimum)
{
    public const int MaxDistance = 100;
    public const double MaxRate = 10;
    public const int MaxMinimum = 10000;

    public static ExchangeSettings Default { get; } = new(true, 5, 1.5, 100);

    public bool IsValid =>
        Distance is >= 1 and <= MaxDistance
        && Rate is >= 1 and <= MaxRate
        && Minimum is >= 1 and <= MaxMinimum;
}
