using Microsoft.EntityFrameworkCore;
using MyBackend.Models;
using MyBackend.Modules.Academy.Infrastructure;
using MyBackend.Modules.AiAgent.Domain;
using MyBackend.Modules.AiAgent.Infrastructure;
using MyBackend.Modules.Broker.Domain;
using MyBackend.Modules.Broker.Infrastructure;
using MyBackend.Modules.Calendar.Infrastructure;
using MyBackend.Modules.Events.Infrastructure;
using MyBackend.Modules.FirstSteps.Infrastructure;
using MyBackend.Modules.Journal.Infrastructure;
using MyBackend.Modules.News.Infrastructure;
using MyBackend.Modules.StrategiesScanners.Infrastructure;

namespace MyBackend.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<AiTaskRecord> AiTasks => Set<AiTaskRecord>();
    public DbSet<Mt5Account> Mt5Accounts => Set<Mt5Account>();
    public DbSet<OpenPosition> Mt5OpenPositions => Set<OpenPosition>();
    public DbSet<PendingOrder> Mt5PendingOrders => Set<PendingOrder>();
    public DbSet<SymbolQuote> Mt5SymbolQuotes => Set<SymbolQuote>();
    public DbSet<MarketBar> Mt5MarketBars => Set<MarketBar>();
    public DbSet<TradeDeal> Mt5TradeDeals => Set<TradeDeal>();
    public DbSet<TradeCommand> Mt5TradeCommands => Set<TradeCommand>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.ApplyCalendarStorage();
        modelBuilder.ApplyAiAgentStorage();
        modelBuilder.ApplyBrokerStorage();
        modelBuilder.ApplyEventsStorage();
        modelBuilder.ApplyNewsStorage();
        modelBuilder.ApplyJournalStorage();
        modelBuilder.ApplyStrategiesScannersStorage();
        modelBuilder.ApplyFirstStepsStorage();
        modelBuilder.ApplyAcademyStorage();
    }
}
