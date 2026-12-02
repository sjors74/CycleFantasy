using CycleManager.Domain.Models;
using Domain.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Domain.Context
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) 
            : base(options) 
        { }

        public DbSet<Event> Events { get; set; }
        public DbSet<Competitor> Competitors { get; set;}
        public DbSet<Team> Teams { get; set;}
        public DbSet<CompetitorsInEvent> CompetitorsInEvent { get; set; }
        public DbSet<Country> Countries { get; set; }
        public DbSet<Stage> Stages { get; set; }
        public DbSet<Configuration> Configurations { get; set; }
        public DbSet<ConfigurationItem> ConfigurationItems { get; set; }
        public DbSet<ConfigurationItemSpecial> ConfigurationItemSpecials { get; set; }
        public DbSet<Result> Results { get; set; }
        public DbSet<SpecialResult> SpecialResults { get; set; }
        public DbSet<GameCompetitorEvent> GameCompetitorsEvent { get; set; }
        public DbSet<GameCompetitorEventPick> GameCompetitorEventPicks { get; set; }
        public DbSet<EventTeam> EventTeam { get; set; }
        public DbSet<ScrapedStageResult> ScrapedStageResults { get; set; }
        public DbSet<ScrapedSpecialResult> ScrapedSpecialResults { get; set; }
        public DbSet<NewsItem> NewsItems { get; set; }
        public DbSet<DeelnemerScore> DeelnemerScores { get; set; }
        public DbSet<DeelnemerPickScore> DeelnemerPickScores { get; set; }
        public DbSet<DeelnemerStageScore> DeelnemerStageScores { get; set; }
        public DbSet<DeelnemerStagePickScore> DeelnemerStagePickScores { get; set; }
        public DbSet<DeelnemerStagePickSpecialScore> DeelnemerStagePickSpecialScores { get; set; }
        public DbSet<ScrapedCompetitor> ScrapedCompetitors { get; set; }
        public DbSet<CompetitorInTeam> CompetitorInTeams { get; set; }
        public DbSet<TeamYear> TeamYear { get; set; }
        public DbSet<SeasonYear> SeasonYears { get; set; }
        public DbSet<RatingCategory> RatingCategories { get; set; }
        public DbSet<CompetitorRating> CompetitorRatings { get; set; }
        public DbSet<ScrapeCompetitorRating> ScrapeCompetitorRatings { get; set; }
        public DbSet<RatingScrapeProgress> RatingScrapeProgress { get; set; }

        // Npgsql accepteert voor 'timestamp with time zone' alleen DateTime met Kind=Utc.
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
            configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
        }

        private sealed class UtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>
        {
            public UtcDateTimeConverter() : base(
                v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
                v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
            { }
        }

        private sealed class NullableUtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime?, DateTime?>
        {
            public NullableUtcDateTimeConverter() : base(
                v => v.HasValue ? (v.Value.Kind == DateTimeKind.Local ? v.Value.ToUniversalTime() : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc)) : v,
                v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v)
            { }
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            UpdateCompetitorTimestamps();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override int SaveChanges()
        {
            return SaveChanges(true);
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            return SaveChangesAsync(true, cancellationToken);
        }

        public override Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            UpdateCompetitorTimestamps();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private void UpdateCompetitorTimestamps()
        {
            foreach (var entry in ChangeTracker.Entries<Competitor>())
            {
                if (entry.State is EntityState.Added or EntityState.Modified)
                {
                    entry.Entity.LastUpdated = DateTime.UtcNow;
                }
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Competitor>()
                .HasOne(c => c.Country)
                .WithMany()
                .HasForeignKey(c => c.CountryId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Stage>()
                .HasOne(e => e.Event)
                .WithMany(s => s.Stages)
                .HasForeignKey(e => e.EventId);

            modelBuilder.Entity<Stage>()
                .HasMany(s => s.Results)
                .WithOne(s => s.Stage)
                .HasForeignKey(r => r.StageId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Stage>()
                .HasMany(s => s.SpecialResults)
                .WithOne(sr => sr.Stage)
                .HasForeignKey(sr => sr.StageId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Event>()
                .HasMany(e => e.Stages)
                .WithOne(s => s.Event)
                .HasForeignKey(s => s.EventId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Event>()
                .HasMany(e => e.GameCompetitorEvents)
                .WithOne(s => s.Event)
                .HasForeignKey(s => s.EventId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Event>()
                .HasOne(e => e.Configuration);
            modelBuilder.Entity<Configuration>().HasMany(c => c.ConfigurationItems);

            modelBuilder.Entity<CompetitorsInEvent>()
                .HasOne(c => c.Event)
                .WithMany(e => e.CompetitorsInEvent)
                .HasForeignKey(c => c.EventId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CompetitorsInEvent>()
                .HasOne(c => c.CompetitorInTeam)
                .WithMany()
                .HasForeignKey(c => c.CompetitorInTeamId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<GameCompetitorEvent>()
                .HasOne(g => g.User)
                .WithMany()
                .HasForeignKey(g => g.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<GameCompetitorEvent>()
                .HasOne(gce => gce.Event)
                .WithMany(e => e.GameCompetitorEvents)
                .HasForeignKey(gce => gce.EventId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<GameCompetitorEvent>()
                .HasMany(gce => gce.Renners)
                .WithOne(p => p.GameCompetitorEvent)
                .HasForeignKey(p => p.GameCompetitorEventId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<GameCompetitorEventPick>()
              .HasOne(p => p.CompetitorsInEvent)
              .WithMany(c => c.GameCompetitorEventPicks)
              .HasForeignKey(p => p.CompetitorsInEventId)
              .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<GameCompetitorEventPick>()
                .HasOne(p => p.GameCompetitorEvent)
                .WithMany(gce => gce.Renners)
                .HasForeignKey(p => p.GameCompetitorEventId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<EventTeam>()
                .HasKey(et => new { et.EventId, et.TeamId });

            modelBuilder.Entity<DeelnemerPickScore>()
                .HasIndex(x => x.GameCompetitorEventPickId)
                .IsUnique();

            modelBuilder.Entity<DeelnemerStagePickScore>()
                .HasIndex(x => new { x.GameCompetitorEventPickId, x.StageId })
                .IsUnique();

            modelBuilder.Entity<DeelnemerStageScore>()
                .HasIndex(x => new { x.GameCompetitorEventId, x.StageId })
                .IsUnique();

            modelBuilder.Entity<DeelnemerScore>()
                .HasOne(ds => ds.GameCompetitorEvent)
                .WithMany()
                .HasForeignKey(ds => ds.GameCompetitorEventId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CompetitorInTeam>()
                .HasOne(cit => cit.Competitor)
                .WithMany(c => c.CompetitorInTeams)
                .HasForeignKey(cit => cit.CompetitorId);

            modelBuilder.Entity<CompetitorInTeam>()
                .HasOne(cit => cit.TeamYear)
                .WithMany(t => t.CompetitorInTeams)
                .HasForeignKey(cit => cit.TeamYearId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<SpecialResult>()
                .HasOne(s => s.CompetitorInEvent)
                .WithMany()
                .HasForeignKey(s => s.CompetitorInEventId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<SpecialResult>()
                .HasOne(s => s.Special)
                .WithMany()
                .HasForeignKey(s => s.SpecialId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<IdentityUserToken<string>>(b =>
            {
                b.Property(t => t.Name).HasMaxLength(450);
                b.Property(t => t.LoginProvider).HasMaxLength(450);
            });

            modelBuilder.Entity<IdentityUserLogin<string>>(b =>
            {
                b.Property(t => t.LoginProvider).HasMaxLength(450);
                b.Property(t => t.ProviderKey).HasMaxLength(450);
            });

            modelBuilder.Entity<CompetitorRating>()
                .HasIndex(x => new
                {
                    x.CompetitorId,
                    x.RatingCategoryId,
                    x.RatingDate
                })
                .IsUnique();

            modelBuilder.Entity<RatingScrapeProgress>()
                .HasIndex(x => x.RatingCategoryId)
                .IsUnique();

            modelBuilder.Entity<ConfigurationItemSpecial>()
                .Property(x => x.Question)
                .HasConversion<int>();

            modelBuilder.Entity<Stage>()
                .Property(x => x.ScrapeStatus)
                .HasConversion<int>();

            modelBuilder.Entity<DeelnemerStagePickSpecialScore>()
                .Property(x => x.QuestionType)
                .HasConversion<int>();

            modelBuilder.Entity<ScrapedSpecialResult>()
                .Property(x => x.QuestionType)
                .HasConversion<int>();
        }
    }
}
