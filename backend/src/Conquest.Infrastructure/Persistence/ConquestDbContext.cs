using Conquest.Domain;
using Conquest.Domain.Combat;
using Conquest.Domain.Villages;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Conquest.Infrastructure.Persistence;

public sealed class ConquestDbContext(DbContextOptions<ConquestDbContext> options)
    : IdentityUserContext<User, Guid>(options), IDataProtectionKeyContext
{
    public const string EmailIndex = "EmailIndex";

    public DbSet<World> Worlds => Set<World>();
    public DbSet<Village> Villages => Set<Village>();
    public DbSet<GameEvent> Events => Set<GameEvent>();
    public DbSet<ConstructionOrder> ConstructionOrders => Set<ConstructionOrder>();
    public DbSet<TrainingOrder> TrainingOrders => Set<TrainingOrder>();
    public DbSet<ResearchOrder> ResearchOrders => Set<ResearchOrder>();
    public DbSet<ArmyMovement> Movements => Set<ArmyMovement>();
    public DbSet<Stationed> Stationed => Set<Stationed>();
    public DbSet<BattleReport> BattleReports => Set<BattleReport>();
    public DbSet<MerchantTrip> Trades => Set<MerchantTrip>();
    public DbSet<TradeReport> TradeReports => Set<TradeReport>();
    public DbSet<TradeOffer> TradeOffers => Set<TradeOffer>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Clan> Clans => Set<Clan>();
    public DbSet<ClanMember> ClanMembers => Set<ClanMember>();
    public DbSet<ClanInvite> ClanInvites => Set<ClanInvite>();
    public DbSet<ClanRelation> ClanRelations => Set<ClanRelation>();
    public DbSet<ClanMessage> ClanMessages => Set<ClanMessage>();
    public DbSet<NewsItem> News => Set<NewsItem>();
    public DbSet<Feedback> Feedback => Set<Feedback>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<RequestLog> RequestLogs => Set<RequestLog>();
    public DbSet<LoginRecord> LoginRecords => Set<LoginRecord>();
    public DbSet<OutboxEmail> OutboxEmails => Set<OutboxEmail>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<OutboxPush> OutboxPushes => Set<OutboxPush>();
    public DbSet<WarehouseNotice> WarehouseNotices => Set<WarehouseNotice>();
    public DbSet<PushKey> PushKeys => Set<PushKey>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // One account per e-mail address, enforced by the database too.
        builder.Entity<User>().HasIndex(u => u.NormalizedEmail).HasDatabaseName(EmailIndex).IsUnique();

        builder.Entity<User>().Property(u => u.BanReason).HasMaxLength(User.MaxBanReasonLength);

        builder.Entity<UserProfile>(profile =>
        {
            profile.HasKey(p => p.UserId);
            profile.Property(p => p.About).HasMaxLength(UserProfile.MaxAboutLength);
            profile.Property(p => p.AvatarType).HasMaxLength(20);
            profile.HasOne<User>().WithOne().HasForeignKey<UserProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<World>(world =>
        {
            world.Property(w => w.Name).HasMaxLength(50);
            // A world that was there before the obelisk gets the same defaults as a new one.
            world.Property(w => w.ObeliskSpearmen).HasDefaultValue(200);
            world.Property(w => w.ObeliskSwordsmen).HasDefaultValue(200);
            world.Property(w => w.ObeliskProtectionMinutes).HasDefaultValue(30);
            world.Property(w => w.ObeliskBonusPercent).HasDefaultValue(25);
            world.HasData(new World { Id = World.DefaultId, Name = "Dünya 1" });
        });

        builder.Entity<Village>(village =>
        {
            village.Property(v => v.Name).HasMaxLength(50);
            village.Property(v => v.Version).IsRowVersion();
            // Villages founded before there were missionaries are at full loyalty, whatever the date.
            village.Property(v => v.LoyaltyChangedAt).HasDefaultValueSql("now()");
            village.Ignore(v => v.Points);
            village.Ignore(v => v.Merchants);
            village.Ignore(v => v.PopulationCapacity);
            // Villages founded before there were units start with none of each.
            village.Property(v => v.Units).HasDefaultValueSql("'{0,0,0,0,0,0,0,0,0,0}'");
            village.Property(v => v.Researched).HasDefaultValueSql("'{}'");
            village.Property(v => v.IsCapital).HasDefaultValue(false);
            village.Property(v => v.HasFounded).HasDefaultValue(false);
            village.Property(v => v.IsObelisk).HasDefaultValue(false);
            village.Property(v => v.ProductionBonusPercent).HasDefaultValue(0);
            village.HasIndex(v => v.WorldId).HasFilter("\"IsObelisk\"").IsUnique();
            village.HasOne<User>().WithMany().HasForeignKey(v => v.ObeliskHolderId).OnDelete(DeleteBehavior.SetNull);
            village.HasIndex(v => new { v.WorldId, v.X, v.Y }).IsUnique();
            village.HasIndex(v => v.OwnerId);
            village.HasOne<World>().WithMany().HasForeignKey(v => v.WorldId).OnDelete(DeleteBehavior.Restrict);
            village.HasOne<User>().WithMany().HasForeignKey(v => v.OwnerId).OnDelete(DeleteBehavior.SetNull);
            village.HasMany(v => v.Buildings).WithOne().HasForeignKey(b => b.VillageId);
        });

        // All event kinds share one table, so that they have a single time order.
        builder.Entity<GameEvent>(gameEvent =>
        {
            gameEvent.ToTable("GameEvents");
            gameEvent.HasDiscriminator<string>("Type")
                .HasValue<ConstructionOrder>("Construction")
                .HasValue<TrainingOrder>("Training")
                .HasValue<ArmyMovement>("Movement")
                .HasValue<ResearchOrder>("Research")
                .HasValue<MerchantTrip>("Trade");
            gameEvent.Property(e => e.Version).IsRowVersion();
            gameEvent.Property<string>("Type").HasMaxLength(30);
            gameEvent.HasIndex(e => new { e.DueAt, e.Id });
            gameEvent.HasIndex(e => e.VillageId);
            gameEvent.HasOne<Village>().WithMany().HasForeignKey(e => e.VillageId);
        });
        builder.Entity<ConstructionOrder>();
        // Both name a unit, in one column.
        builder.Entity<ResearchOrder>().Property(o => o.UnitId).HasColumnName("UnitId");
        builder.Entity<TrainingOrder>().Ignore(o => o.EndsAt);
        builder.Entity<TrainingOrder>().Property(o => o.UnitId).HasColumnName("UnitId");
        builder.Entity<ArmyMovement>(movement =>
        {
            movement.HasIndex(m => m.TargetVillageId);
            movement.HasOne<Village>().WithMany().HasForeignKey(m => m.TargetVillageId)
                .OnDelete(DeleteBehavior.Restrict);
            // Armies and merchants share these columns. The names are spelled out so that adding an
            // event kind cannot move existing rows to differently named columns.
            movement.Property(m => m.TargetVillageId).HasColumnName("TargetVillageId");
            movement.Property(m => m.Returning).HasColumnName("Returning");
            movement.Property(m => m.Support).HasDefaultValue(false);
            movement.Property(m => m.Founding).HasDefaultValue(false);
            movement.Property(m => m.SentAt).HasColumnName("SentAt");
            movement.Property(m => m.TravelSeconds).HasColumnName("TravelSeconds");
            movement.Property(m => m.Wood).HasColumnName("ArmyMovement_Wood");
            movement.Property(m => m.Clay).HasColumnName("ArmyMovement_Clay");
            movement.Property(m => m.Iron).HasColumnName("ArmyMovement_Iron");
        });
        builder.Entity<Stationed>(stationed =>
        {
            stationed.Property(s => s.Version).IsRowVersion();
            stationed.HasIndex(s => new { s.HomeVillageId, s.HostVillageId }).IsUnique();
            stationed.HasIndex(s => s.HostVillageId);
            stationed.HasOne<Village>().WithMany().HasForeignKey(s => s.HomeVillageId).OnDelete(DeleteBehavior.Restrict);
            stationed.HasOne<Village>().WithMany().HasForeignKey(s => s.HostVillageId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<MerchantTrip>(trip =>
        {
            trip.HasIndex(t => t.TargetVillageId);
            trip.HasOne<Village>().WithMany().HasForeignKey(t => t.TargetVillageId)
                .OnDelete(DeleteBehavior.Restrict);
            trip.Property(t => t.TargetVillageId).HasColumnName("TargetVillageId");
            trip.Property(t => t.Returning).HasColumnName("Returning");
            trip.Property(t => t.Bound).HasColumnName("Bound").HasDefaultValue(false);
            trip.Property(t => t.Exchange).HasColumnName("Exchange").HasDefaultValue(false);
            trip.Property(t => t.ExchangeKind).HasColumnName("ExchangeKind").HasDefaultValue(ResourceKind.Wood);
            trip.Property(t => t.ExchangeAmount).HasColumnName("ExchangeAmount").HasDefaultValue(0);
            trip.Property(t => t.SentAt).HasColumnName("SentAt");
            trip.Property(t => t.TravelSeconds).HasColumnName("TravelSeconds");
            trip.Property(t => t.Wood).HasColumnName("ArmyMovement_Wood");
            trip.Property(t => t.Clay).HasColumnName("ArmyMovement_Clay");
            trip.Property(t => t.Iron).HasColumnName("ArmyMovement_Iron");
        });

        builder.Entity<TradeOffer>(offer =>
        {
            offer.Property(o => o.Version).IsRowVersion();
            offer.Property(o => o.Give).HasConversion<string>().HasMaxLength(10);
            offer.Property(o => o.Want).HasConversion<string>().HasMaxLength(10);
            offer.Ignore(o => o.Merchants);
            offer.HasIndex(o => o.VillageId);
            offer.HasIndex(o => o.OwnerId);
            offer.HasOne<Village>().WithMany().HasForeignKey(o => o.VillageId);
            offer.HasOne<User>().WithMany().HasForeignKey(o => o.OwnerId);
        });

        builder.Entity<TradeReport>(report =>
        {
            report.Property(r => r.SenderVillage).HasMaxLength(50);
            report.Property(r => r.ReceiverVillage).HasMaxLength(50);
            report.HasIndex(r => new { r.SenderId, r.At });
            report.HasIndex(r => new { r.ReceiverId, r.At });
            report.HasOne<User>().WithMany().HasForeignKey(r => r.SenderId).OnDelete(DeleteBehavior.SetNull);
            report.HasOne<User>().WithMany().HasForeignKey(r => r.ReceiverId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<BattleReport>(report =>
        {
            report.Property(r => r.AttackerVillage).HasMaxLength(50);
            report.Property(r => r.DefenderVillage).HasMaxLength(50);
            report.HasIndex(r => new { r.AttackerId, r.At });
            report.HasIndex(r => new { r.DefenderId, r.At });
            report.HasOne<User>().WithMany().HasForeignKey(r => r.AttackerId).OnDelete(DeleteBehavior.SetNull);
            report.HasOne<User>().WithMany().HasForeignKey(r => r.DefenderId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Feedback>(feedback =>
        {
            feedback.Property(f => f.Body).HasMaxLength(Persistence.Feedback.MaxBodyLength);
            feedback.HasIndex(f => f.CreatedAt);
            feedback.HasIndex(f => f.UserId);
            feedback.HasOne<User>().WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<AppSetting>(setting =>
        {
            setting.HasKey(s => s.Key);
            setting.Property(s => s.Key).HasMaxLength(AppSetting.MaxKeyLength);
            setting.Property(s => s.Value).HasMaxLength(AppSetting.MaxValueLength);
        });

        builder.Entity<RequestLog>(log =>
        {
            log.Property(r => r.Method).HasMaxLength(10);
            log.Property(r => r.Path).HasMaxLength(RequestLog.MaxPathLength);
            log.Property(r => r.Address).HasMaxLength(45);
            log.Property(r => r.UserAgent).HasMaxLength(RequestLog.MaxUserAgentLength);
            log.HasIndex(r => new { r.UserId, r.At });
            log.HasIndex(r => r.At);
            log.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PushSubscription>(subscription =>
        {
            subscription.HasIndex(s => s.Endpoint).IsUnique();
            subscription.HasIndex(s => s.UserId);
            subscription.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<OutboxPush>()
            .HasOne<User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<WarehouseNotice>(notice =>
        {
            notice.HasKey(n => n.VillageId);
            notice.HasOne<Village>().WithOne().HasForeignKey<WarehouseNotice>(n => n.VillageId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<PushKey>().Property(k => k.Id).ValueGeneratedNever();

        builder.Entity<Message>(message =>
        {
            message.Property(m => m.Subject).HasMaxLength(Message.MaxSubjectLength);
            message.Property(m => m.Body).HasMaxLength(Message.MaxBodyLength);
            message.HasIndex(m => new { m.RecipientId, m.SentAt });
            message.HasIndex(m => new { m.SenderId, m.SentAt });
            message.HasOne<User>().WithMany().HasForeignKey(m => m.SenderId).OnDelete(DeleteBehavior.SetNull);
            message.HasOne<User>().WithMany().HasForeignKey(m => m.RecipientId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Clan>(clan =>
        {
            clan.Property(c => c.Name).HasMaxLength(Clan.MaxNameLength);
            clan.Property(c => c.Tag).HasMaxLength(Clan.MaxTagLength);
            clan.Property(c => c.NormalizedName).HasMaxLength(Clan.MaxNameLength);
            clan.Property(c => c.NormalizedTag).HasMaxLength(Clan.MaxTagLength);
            clan.Property(c => c.Description).HasMaxLength(Clan.MaxDescriptionLength);
            clan.HasIndex(c => c.NormalizedName).IsUnique();
            clan.HasIndex(c => c.NormalizedTag).IsUnique();
        });

        // The unique index on the user is what keeps a player in one clan, even for two requests at once.
        builder.Entity<ClanMember>(member =>
        {
            member.HasIndex(m => m.UserId).IsUnique();
            member.HasIndex(m => m.ClanId);
            member.HasOne<Clan>().WithMany().HasForeignKey(m => m.ClanId).OnDelete(DeleteBehavior.Cascade);
            member.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ClanInvite>(invite =>
        {
            invite.HasIndex(i => new { i.ClanId, i.UserId }).IsUnique();
            invite.HasIndex(i => i.UserId);
            invite.HasOne<Clan>().WithMany().HasForeignKey(i => i.ClanId).OnDelete(DeleteBehavior.Cascade);
            invite.HasOne<User>().WithMany().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.Cascade);
            invite.HasOne<User>().WithMany().HasForeignKey(i => i.InvitedBy).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<ClanRelation>(relation =>
        {
            relation.HasIndex(r => new { r.ClanA, r.ClanB }).IsUnique();
            relation.HasIndex(r => r.ClanB);
            relation.HasOne<Clan>().WithMany().HasForeignKey(r => r.ClanA).OnDelete(DeleteBehavior.Cascade);
            relation.HasOne<Clan>().WithMany().HasForeignKey(r => r.ClanB).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ClanMessage>(message =>
        {
            message.Property(m => m.Text).HasMaxLength(ClanMessage.MaxLength);
            message.HasIndex(m => new { m.ClanId, m.Id });
            message.HasOne<Clan>().WithMany().HasForeignKey(m => m.ClanId).OnDelete(DeleteBehavior.Cascade);
            message.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<VillageBuilding>().HasKey(b => new { b.VillageId, b.BuildingId });

        builder.Entity<LoginRecord>(record =>
        {
            record.Property(r => r.IpAddress).HasMaxLength(45);
            record.HasIndex(r => new { r.UserId, r.At });
            record.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<OutboxEmail>().HasIndex(e => e.NextAttemptAt).HasFilter("\"SentAt\" IS NULL");
    }
}
