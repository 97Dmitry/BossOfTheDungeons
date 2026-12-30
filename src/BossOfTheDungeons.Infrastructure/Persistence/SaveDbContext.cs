using System.Text.Json;
using BossOfTheDungeons.Application.Chronicle;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Infrastructure.Persistence.Model;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BossOfTheDungeons.Infrastructure.Persistence;

internal sealed class SaveDbContext(SqliteConnection connection) : DbContext
{
    internal DbSet<CampaignRow> Campaigns => Set<CampaignRow>();
    internal DbSet<HeroRow> Heroes => Set<HeroRow>();
    internal DbSet<DecisionRow> Decisions => Set<DecisionRow>();
    internal DbSet<OwnerRow> Owners => Set<OwnerRow>();
    internal DbSet<CommitRow> Commits => Set<CommitRow>();
    internal DbSet<ChronicleRow> Chronicles => Set<ChronicleRow>();
    internal DbSet<AttemptRow> Attempts => Set<AttemptRow>();
    internal DbSet<BestTimeRow> Records => Set<BestTimeRow>();
    internal DbSet<DiscoveryRow> Discoveries => Set<DiscoveryRow>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseSqlite(connection).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration) =>
        configuration.Properties<Guid>().HaveConversion<string>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var campaign = model.Entity<CampaignRow>();
        campaign.ToTable("campaign", table =>
        {
            table.HasCheckConstraint("single_campaign", "slot = 1");
            table.HasCheckConstraint("campaign_kind", "kind IN ('solo','party','network')");
            table.HasCheckConstraint("party_size", "party_size BETWEEN 1 AND 4 AND (kind = 'solo') = (party_size = 1)");
            table.HasCheckConstraint("solo_rules", "(mode IS NOT NULL) = (kind = 'solo') AND (challenge IS NOT NULL) = (kind = 'solo')");
            table.HasCheckConstraint("history_length",
                $"(history_length IS NULL) = (kind = 'network') AND (history_length IS NULL OR history_length BETWEEN 0 AND {Campaign.DecisionLimit})");
        });
        campaign.HasKey(c => c.Attempt);
        campaign.Property(c => c.Attempt).ValueGeneratedNever();
        campaign.HasIndex(c => c.Slot).IsUnique();

        var hero = model.Entity<HeroRow>();
        hero.ToTable("hero", table => table.HasCheckConstraint("seat", "seat BETWEEN 0 AND 3"));
        hero.HasKey(h => h.Seat);
        hero.Property(h => h.Seat).ValueGeneratedNever();
        hero.HasOne<CampaignRow>().WithMany().HasForeignKey(h => h.Attempt).OnDelete(DeleteBehavior.Cascade);

        var owner = model.Entity<OwnerRow>();
        owner.ToTable("network_owner", table =>
        {
            table.HasCheckConstraint("generation", "generation > 0 AND revision >= 0");
            table.HasCheckConstraint("status", "status IN ('Active','Waiting','Transferred')");
            table.HasCheckConstraint("digest", "length(digest) = 64");
        });
        owner.HasKey(o => o.Attempt);
        owner.HasOne<CampaignRow>().WithOne().HasForeignKey<OwnerRow>(o => o.Attempt).OnDelete(DeleteBehavior.Cascade);
        owner.HasOne<HeroRow>().WithMany().HasForeignKey(o => o.Host).OnDelete(DeleteBehavior.Cascade);

        var commit = model.Entity<CommitRow>();
        commit.ToTable("network_commit", table => table.HasCheckConstraint("revision", $"revision BETWEEN 1 AND {Campaign.DecisionLimit}"));
        commit.HasKey(c => c.Revision);
        commit.Property(c => c.Revision).ValueGeneratedNever();
        commit.HasIndex(c => new { c.Seat, c.RequestId }).IsUnique();
        commit.HasOne<OwnerRow>().WithMany().HasForeignKey(c => c.Attempt).OnDelete(DeleteBehavior.Cascade);
        commit.HasOne<HeroRow>().WithMany().HasForeignKey(c => c.Seat).OnDelete(DeleteBehavior.Cascade);

        var decision = model.Entity<DecisionRow>();
        decision.ToTable("decision", table => table.HasCheckConstraint("position", $"position BETWEEN 1 AND {Campaign.DecisionLimit}"));
        decision.HasKey(d => d.Id);
        decision.HasOne<CampaignRow>().WithMany().HasForeignKey(d => d.Attempt).OnDelete(DeleteBehavior.Cascade);
        decision.HasOne<CommitRow>().WithMany().HasForeignKey(d => d.Revision).OnDelete(DeleteBehavior.Cascade);
        decision.HasIndex(d => new { d.Revision, d.Position }).IsUnique();
        decision.HasIndex(d => d.Position).IsUnique().HasFilter("revision IS NULL");

        var archive = model.Entity<ChronicleRow>();
        archive.ToTable("chronicle", table => table.HasCheckConstraint("single_chronicle", "slot = 1"));
        archive.HasKey(c => c.Slot);
        archive.Property(c => c.Slot).ValueGeneratedNever();

        var attempt = model.Entity<AttemptRow>();
        attempt.ToTable("attempt", table => table.HasCheckConstraint("position", $"position BETWEEN 1 AND {RunBook.Limit}"));
        attempt.HasKey(a => a.Position);
        attempt.Property(a => a.Position).ValueGeneratedNever();
        attempt.HasIndex(a => a.Id).IsUnique();

        var record = model.Entity<BestTimeRow>();
        record.ToTable("best_time", table => table.HasCheckConstraint("record_values", "position > 0 AND ticks > 0"));
        record.HasKey(r => r.Position);
        record.Property(r => r.Position).ValueGeneratedNever();
        record.HasIndex(r => r.Group).IsUnique();

        var discovery = model.Entity<DiscoveryRow>();
        discovery.ToTable("discovery");
        discovery.HasKey(d => new { d.Category, d.Value });

        // SQLite's INTEGER affinity alone accepts fractions and values that
        // would be truncated by a CLR Int32 read. Keep storage types exact.
        foreach (var type in model.Model.GetEntityTypes())
        {
            var checks = new List<string>();
            foreach (var property in type.GetProperties())
            {
                string column = JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name);
                property.SetColumnName(column);
                var clr = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (clr != typeof(int) && clr != typeof(bool)) continue;
                string range = clr == typeof(bool) ? "IN (0,1)" : "BETWEEN -2147483648 AND 2147483647";
                string valid = $"typeof({column}) = 'integer' AND {column} {range}";
                checks.Add(property.IsNullable ? $"({column} IS NULL OR ({valid}))" : valid);
            }
            if (checks.Count > 0)
                model.Entity(type.ClrType).ToTable(t => t.HasCheckConstraint("integer_values", string.Join(" AND ", checks)));
        }
    }
}
