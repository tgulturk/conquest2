using Conquest.Application;
using Conquest.Domain;
using Conquest.Domain.Villages;
using Conquest.Infrastructure.Persistence;

namespace Conquest.Infrastructure.Push;

/// <summary>
/// Queues notifications. Nothing is saved or sent here: the rows go with the caller's SaveChanges, so a
/// change that is rolled back notifies nobody.
/// </summary>
internal sealed class PushQueue(ConquestDbContext db, TimeProvider time)
{
    public void AttackComing(Guid defender, Village target) =>
        Add(PushKinds.Attack, defender, "Saldırı geliyor!", $"{Place(target)} köyüne bir ordu yürüyor.", $"attack-{target.Id}");

    public void SupportArrived(Guid host, Village village) =>
        Add(PushKinds.Support, host, "Destek geldi", $"{Place(village)} köyüne destek birlikleri ulaştı.", $"support-{village.Id}");

    public void ConstructionDone(Guid owner, Village village) =>
        Add(PushKinds.Construction, owner, "İnşaat bitti", $"{Place(village)} köyünde bir inşaat tamamlandı.", $"construction-{village.Id}");

    public void OfferAccepted(Guid maker, Village village) =>
        Add(PushKinds.Trade, maker, "Takas teklifin kabul edildi", $"{Place(village)} köyünün teklifi kabul edildi, tüccarlar yolda.", $"trade-{village.Id}");

    public void MessageReceived(Guid recipient, string subject) =>
        Add(PushKinds.Message, recipient, "Yeni mesaj", subject, "message");

    public void WarehouseFull(Guid owner, Village village, IEnumerable<string> resources) =>
        Add(PushKinds.Warehouse, owner, "Depo doldu", $"{Place(village)} köyünde {string.Join(", ", resources)} deposu doldu.", $"warehouse-{village.Id}");

    private void Add(PushKinds kind, Guid userId, string title, string body, string tag)
    {
        // Most players have never turned notifications on; nothing is written for them.
        if (db.PushSubscriptions.Any(s => s.UserId == userId && (s.Muted & kind) == 0))
        {
            db.OutboxPushes.Add(new OutboxPush
            {
                UserId = userId, Kind = kind, Title = title, Body = body, Tag = tag, CreatedAt = time.GetUtcNow(),
            });
        }
    }

    private static string Place(Village village) => $"{village.Name} ({village.X}|{village.Y})";
}
