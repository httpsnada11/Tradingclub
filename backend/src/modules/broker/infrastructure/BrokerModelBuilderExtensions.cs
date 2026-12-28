using Microsoft.EntityFrameworkCore;
using MyBackend.Modules.Broker.Domain;

namespace MyBackend.Modules.Broker.Infrastructure;

public static class BrokerModelBuilderExtensions
{
    public static ModelBuilder ApplyBrokerStorage(this ModelBuilder modelBuilder)
    {
        var accounts = modelBuilder.Entity<Mt5Account>();
        accounts.ToTable("mt5_accounts");
        accounts.HasKey(a => a.Id);
        accounts.Property(a => a.Id).HasColumnName("id");
        accounts.Property(a => a.UserId).HasColumnName("user_id").HasMaxLength(64).IsRequired();
        accounts.Property(a => a.Nickname).HasColumnName("nickname").HasMaxLength(80).IsRequired();
        accounts.Property(a => a.ApiKeyHash).HasColumnName("api_key_hash").HasMaxLength(64).IsRequired();
        accounts.Property(a => a.ApiKeyPrefix).HasColumnName("api_key_prefix").HasMaxLength(24).IsRequired();
        accounts.Property(a => a.AccountLogin).HasColumnName("account_login");
        accounts.Property(a => a.BrokerServer).HasColumnName("broker_server").HasMaxLength(120);
        accounts.Property(a => a.AccountType).HasColumnName("account_type").HasConversion<string>().HasMaxLength(16);
        accounts.Property(a => a.Currency).HasColumnName("currency").HasMaxLength(12).IsRequired();
        accounts.Property(a => a.Leverage).HasColumnName("leverage");
        accounts.Property(a => a.Balance).HasColumnName("balance").HasPrecision(18, 2);
        accounts.Property(a => a.Equity).HasColumnName("equity").HasPrecision(18, 2);
        accounts.Property(a => a.Margin).HasColumnName("margin").HasPrecision(18, 2);
        accounts.Property(a => a.FreeMargin).HasColumnName("free_margin").HasPrecision(18, 2);
        accounts.Property(a => a.FloatingProfit).HasColumnName("floating_profit").HasPrecision(18, 2);
        accounts.Property(a => a.IsActive).HasColumnName("is_active");
        accounts.Property(a => a.TerminalConnected).HasColumnName("terminal_connected");
        accounts.Property(a => a.TradeAllowed).HasColumnName("trade_allowed");
        accounts.Property(a => a.MaxLotSize).HasColumnName("max_lot_size").HasPrecision(18, 4).HasDefaultValue(10.0m);
        accounts.Property(a => a.LastHeartbeatAtUtc).HasColumnName("last_heartbeat_at_utc");
        accounts.Property(a => a.LastSyncedDealTimeUtc).HasColumnName("last_synced_deal_time_utc");
        accounts.Property(a => a.CreatedAtUtc).HasColumnName("created_at_utc");
        accounts.Property(a => a.RevokedAtUtc).HasColumnName("revoked_at_utc");

        accounts.HasIndex(a => a.ApiKeyHash).IsUnique();
        accounts.HasIndex(a => a.UserId);
        // Guarantees at most one active MT5 account per user even under concurrent requests.
        accounts.HasIndex(a => a.UserId)
            .HasDatabaseName("ix_mt5_accounts_user_active")
            .IsUnique()
            .HasFilter("is_active = true AND revoked_at_utc IS NULL");

        var positions = modelBuilder.Entity<OpenPosition>();
        positions.ToTable("mt5_open_positions");
        positions.HasKey(p => p.Id);
        positions.Property(p => p.Id).HasColumnName("id");
        positions.Property(p => p.Mt5AccountId).HasColumnName("mt5_account_id");
        positions.Property(p => p.Ticket).HasColumnName("ticket");
        positions.Property(p => p.Symbol).HasColumnName("symbol").HasMaxLength(32).IsRequired();
        positions.Property(p => p.PositionType).HasColumnName("position_type").HasMaxLength(16).IsRequired();
        positions.Property(p => p.Volume).HasColumnName("volume").HasPrecision(18, 4);
        positions.Property(p => p.PriceOpen).HasColumnName("price_open").HasPrecision(18, 6);
        positions.Property(p => p.StopLoss).HasColumnName("stop_loss").HasPrecision(18, 6);
        positions.Property(p => p.TakeProfit).HasColumnName("take_profit").HasPrecision(18, 6);
        positions.Property(p => p.PriceCurrent).HasColumnName("price_current").HasPrecision(18, 6);
        positions.Property(p => p.Swap).HasColumnName("swap").HasPrecision(18, 2);
        positions.Property(p => p.Profit).HasColumnName("profit").HasPrecision(18, 2);
        positions.Property(p => p.Comment).HasColumnName("comment").HasMaxLength(200);
        positions.Property(p => p.OpenedAtUtc).HasColumnName("opened_at_utc");
        positions.Property(p => p.UpdatedAtUtc).HasColumnName("updated_at_utc");
        positions.HasIndex(p => new { p.Mt5AccountId, p.Ticket }).IsUnique();
        positions.HasOne<Mt5Account>()
            .WithMany(a => a.OpenPositions)
            .HasForeignKey(p => p.Mt5AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        var deals = modelBuilder.Entity<TradeDeal>();
        deals.ToTable("mt5_trade_deals");
        deals.HasKey(d => d.Id);
        deals.Property(d => d.Id).HasColumnName("id");
        deals.Property(d => d.Mt5AccountId).HasColumnName("mt5_account_id");
        deals.Property(d => d.DealTicket).HasColumnName("deal_ticket");
        deals.Property(d => d.OrderTicket).HasColumnName("order_ticket");
        deals.Property(d => d.PositionId).HasColumnName("position_id");
        deals.Property(d => d.Symbol).HasColumnName("symbol").HasMaxLength(32).IsRequired();
        deals.Property(d => d.DealType).HasColumnName("deal_type").HasMaxLength(20).IsRequired();
        deals.Property(d => d.EntryType).HasColumnName("entry_type").HasMaxLength(16).IsRequired();
        deals.Property(d => d.Volume).HasColumnName("volume").HasPrecision(18, 4);
        deals.Property(d => d.Price).HasColumnName("price").HasPrecision(18, 6);
        deals.Property(d => d.Commission).HasColumnName("commission").HasPrecision(18, 2);
        deals.Property(d => d.Swap).HasColumnName("swap").HasPrecision(18, 2);
        deals.Property(d => d.Profit).HasColumnName("profit").HasPrecision(18, 2);
        deals.Property(d => d.Fee).HasColumnName("fee").HasPrecision(18, 2);
        deals.Property(d => d.StopLoss).HasColumnName("stop_loss").HasPrecision(18, 6);
        deals.Property(d => d.TakeProfit).HasColumnName("take_profit").HasPrecision(18, 6);
        deals.Property(d => d.Comment).HasColumnName("comment").HasMaxLength(200);
        deals.Property(d => d.DealTimeUtc).HasColumnName("deal_time_utc");
        deals.Property(d => d.SyncedAtUtc).HasColumnName("synced_at_utc");
        deals.HasIndex(d => new { d.Mt5AccountId, d.DealTicket }).IsUnique();
        deals.HasIndex(d => new { d.Mt5AccountId, d.PositionId });
        deals.HasIndex(d => new { d.Mt5AccountId, d.DealTimeUtc });
        deals.HasOne<Mt5Account>()
            .WithMany(a => a.Deals)
            .HasForeignKey(d => d.Mt5AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        var commands = modelBuilder.Entity<TradeCommand>();
        commands.ToTable("mt5_trade_commands");
        commands.HasKey(c => c.Id);
        commands.Property(c => c.Id).HasColumnName("id");
        commands.Property(c => c.ClientOrderId).HasColumnName("client_order_id").HasMaxLength(80).IsRequired();
        commands.Property(c => c.Mt5AccountId).HasColumnName("mt5_account_id");
        commands.Property(c => c.UserId).HasColumnName("user_id").HasMaxLength(64).IsRequired();
        commands.Property(c => c.Action).HasColumnName("action").HasConversion<string>().HasMaxLength(24);
        commands.Property(c => c.Symbol).HasColumnName("symbol").HasMaxLength(32).IsRequired();
        commands.Property(c => c.Volume).HasColumnName("volume").HasPrecision(18, 4);
        commands.Property(c => c.Price).HasColumnName("price").HasPrecision(18, 6);
        commands.Property(c => c.StopLoss).HasColumnName("stop_loss").HasPrecision(18, 6);
        commands.Property(c => c.TakeProfit).HasColumnName("take_profit").HasPrecision(18, 6);
        commands.Property(c => c.TargetTicket).HasColumnName("target_ticket");
        commands.Property(c => c.Comment).HasColumnName("comment").HasMaxLength(120);
        commands.Property(c => c.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
        commands.Property(c => c.Mt5Retcode).HasColumnName("mt5_retcode");
        commands.Property(c => c.Mt5Ticket).HasColumnName("mt5_ticket");
        commands.Property(c => c.ExecutedPrice).HasColumnName("executed_price").HasPrecision(18, 6);
        commands.Property(c => c.ErrorMessage).HasColumnName("error_message").HasMaxLength(400);
        commands.Property(c => c.CreatedAtUtc).HasColumnName("created_at_utc");
        commands.Property(c => c.SentAtUtc).HasColumnName("sent_at_utc");
        commands.Property(c => c.CompletedAtUtc).HasColumnName("completed_at_utc");
        commands.Property(c => c.ExpiresAtUtc).HasColumnName("expires_at_utc");

        commands.HasIndex(c => c.ClientOrderId).IsUnique();
        commands.HasIndex(c => new { c.Mt5AccountId, c.Status, c.ExpiresAtUtc });
        commands.HasOne<Mt5Account>()
            .WithMany(a => a.Commands)
            .HasForeignKey(c => c.Mt5AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        var pendingOrders = modelBuilder.Entity<PendingOrder>();
        pendingOrders.ToTable("mt5_pending_orders");
        pendingOrders.HasKey(o => o.Id);
        pendingOrders.Property(o => o.Id).HasColumnName("id");
        pendingOrders.Property(o => o.Mt5AccountId).HasColumnName("mt5_account_id");
        pendingOrders.Property(o => o.Ticket).HasColumnName("ticket");
        pendingOrders.Property(o => o.Symbol).HasColumnName("symbol").HasMaxLength(32).IsRequired();
        pendingOrders.Property(o => o.OrderType).HasColumnName("order_type").HasMaxLength(24).IsRequired();
        pendingOrders.Property(o => o.Volume).HasColumnName("volume").HasPrecision(18, 4);
        pendingOrders.Property(o => o.PriceOpen).HasColumnName("price_open").HasPrecision(18, 6);
        pendingOrders.Property(o => o.StopLoss).HasColumnName("stop_loss").HasPrecision(18, 6);
        pendingOrders.Property(o => o.TakeProfit).HasColumnName("take_profit").HasPrecision(18, 6);
        pendingOrders.Property(o => o.PriceCurrent).HasColumnName("price_current").HasPrecision(18, 6);
        pendingOrders.Property(o => o.Comment).HasColumnName("comment").HasMaxLength(200);
        pendingOrders.Property(o => o.PlacedAtUtc).HasColumnName("placed_at_utc");
        pendingOrders.Property(o => o.UpdatedAtUtc).HasColumnName("updated_at_utc");
        pendingOrders.HasIndex(o => new { o.Mt5AccountId, o.Ticket }).IsUnique();
        pendingOrders.HasOne<Mt5Account>()
            .WithMany(a => a.PendingOrders)
            .HasForeignKey(o => o.Mt5AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        var quotes = modelBuilder.Entity<SymbolQuote>();
        quotes.ToTable("mt5_symbol_quotes");
        quotes.HasKey(q => q.Id);
        quotes.Property(q => q.Id).HasColumnName("id");
        quotes.Property(q => q.Mt5AccountId).HasColumnName("mt5_account_id");
        quotes.Property(q => q.Symbol).HasColumnName("symbol").HasMaxLength(32).IsRequired();
        quotes.Property(q => q.Bid).HasColumnName("bid").HasPrecision(18, 6);
        quotes.Property(q => q.Ask).HasColumnName("ask").HasPrecision(18, 6);
        quotes.Property(q => q.SpreadPoints).HasColumnName("spread_points");
        quotes.Property(q => q.Digits).HasColumnName("digits");
        quotes.Property(q => q.UpdatedAtUtc).HasColumnName("updated_at_utc");
        quotes.HasIndex(q => new { q.Mt5AccountId, q.Symbol }).IsUnique();
        quotes.HasOne<Mt5Account>()
            .WithMany(a => a.SymbolQuotes)
            .HasForeignKey(q => q.Mt5AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        var bars = modelBuilder.Entity<MarketBar>();
        bars.ToTable("mt5_market_bars");
        bars.HasKey(b => b.Id);
        bars.Property(b => b.Id).HasColumnName("id");
        bars.Property(b => b.Symbol).HasColumnName("symbol").HasMaxLength(32).IsRequired();
        bars.Property(b => b.Timeframe).HasColumnName("timeframe").HasMaxLength(8).IsRequired();
        bars.Property(b => b.BarTimeUtc).HasColumnName("bar_time_utc");
        bars.Property(b => b.Open).HasColumnName("open").HasPrecision(18, 6);
        bars.Property(b => b.High).HasColumnName("high").HasPrecision(18, 6);
        bars.Property(b => b.Low).HasColumnName("low").HasPrecision(18, 6);
        bars.Property(b => b.Close).HasColumnName("close").HasPrecision(18, 6);
        bars.Property(b => b.Volume).HasColumnName("volume");
        bars.Property(b => b.UpdatedAtUtc).HasColumnName("updated_at_utc");
        bars.HasIndex(b => new { b.Symbol, b.Timeframe, b.BarTimeUtc }).IsUnique();

        return modelBuilder;
    }
}
