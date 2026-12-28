using Microsoft.EntityFrameworkCore;
using MyBackend.Models;

namespace MyBackend.Modules.Journal.Infrastructure;

public static class JournalModelBuilderExtensions
{
    public static ModelBuilder ApplyJournalStorage(this ModelBuilder modelBuilder)
    {
        var connectedAccounts = modelBuilder.Entity<ConnectedAccountRecord>();
        connectedAccounts.ToTable("connected_accounts");
        connectedAccounts.HasKey(a => a.Id);
        connectedAccounts.Property(a => a.Id).HasColumnName("id");
        connectedAccounts.Property(a => a.UserId).HasColumnName("user_id").IsRequired();
        connectedAccounts.Property(a => a.Platform).HasColumnName("platform").HasMaxLength(32).IsRequired();
        connectedAccounts.Property(a => a.Broker).HasColumnName("broker").HasMaxLength(120).IsRequired();
        connectedAccounts.Property(a => a.Server).HasColumnName("server").HasMaxLength(120).IsRequired();
        connectedAccounts.Property(a => a.ExternalAccountId).HasColumnName("external_account_id").HasMaxLength(64).IsRequired();
        connectedAccounts.Property(a => a.AccountMode).HasColumnName("account_mode").HasMaxLength(16).IsRequired();
        connectedAccounts.Property(a => a.KeyHash).HasColumnName("key_hash").HasMaxLength(128);
        connectedAccounts.Property(a => a.Status).HasColumnName("status").HasMaxLength(16).IsRequired().HasDefaultValue("active");
        connectedAccounts.Property(a => a.LastSyncAtUtc).HasColumnName("last_sync_at_utc");
        connectedAccounts.Property(a => a.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        connectedAccounts.Property(a => a.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        connectedAccounts.HasIndex(a => new { a.Platform, a.Server, a.ExternalAccountId })
            .IsUnique()
            .HasDatabaseName("ux_connected_accounts_platform_server_external");
        connectedAccounts.HasIndex(a => a.KeyHash)
            .IsUnique()
            .HasFilter("\"key_hash\" IS NOT NULL")
            .HasDatabaseName("ux_connected_accounts_key_hash");
        connectedAccounts.HasIndex(a => a.UserId).HasDatabaseName("ix_connected_accounts_user_id");
        connectedAccounts.HasOne<User>()
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .HasConstraintName("FK_connected_accounts_users_user_id")
            .OnDelete(DeleteBehavior.Cascade);

        var trades = modelBuilder.Entity<TradeRecord>();
        trades.ToTable("trades");
        trades.HasKey(t => t.Id);
        trades.Property(t => t.Id).HasColumnName("id");
        trades.Property(t => t.UserId).HasColumnName("user_id").IsRequired();
        trades.Property(t => t.ConnectedAccountId).HasColumnName("connected_account_id");
        trades.Property(t => t.Platform).HasColumnName("platform").HasMaxLength(32).IsRequired();
        trades.Property(t => t.Source).HasColumnName("source").HasMaxLength(32).IsRequired();
        trades.Property(t => t.ExternalTradeId).HasColumnName("external_trade_id").HasMaxLength(128);
        trades.Property(t => t.Symbol).HasColumnName("symbol").HasMaxLength(40).IsRequired();
        trades.Property(t => t.Direction).HasColumnName("direction").HasMaxLength(10).IsRequired();
        trades.Property(t => t.Volume).HasColumnName("volume").HasPrecision(20, 8).IsRequired();
        trades.Property(t => t.OpenPrice).HasColumnName("open_price").HasPrecision(20, 8);
        trades.Property(t => t.ClosePrice).HasColumnName("close_price").HasPrecision(20, 8);
        trades.Property(t => t.OpenedAtUtc).HasColumnName("opened_at_utc").IsRequired();
        trades.Property(t => t.ClosedAtUtc).HasColumnName("closed_at_utc");
        trades.Property(t => t.RealizedPnl).HasColumnName("realized_pnl").HasPrecision(20, 8);
        trades.Property(t => t.Commission).HasColumnName("commission").HasPrecision(20, 8);
        trades.Property(t => t.Swap).HasColumnName("swap").HasPrecision(20, 8);
        trades.Property(t => t.Currency).HasColumnName("currency").HasMaxLength(8);
        trades.Property(t => t.RawPayload).HasColumnName("raw_payload").HasColumnType("jsonb");
        trades.Property(t => t.SchemaVersion).HasColumnName("schema_version").IsRequired().HasDefaultValue(1);
        trades.Property(t => t.DeletedAtUtc).HasColumnName("deleted_at_utc");
        trades.Property(t => t.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        trades.Property(t => t.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        trades.HasOne(t => t.ConnectedAccount)
            .WithMany(a => a.Trades)
            .HasForeignKey(t => t.ConnectedAccountId)
            .HasConstraintName("FK_trades_connected_accounts_connected_account_id")
            .OnDelete(DeleteBehavior.Restrict);
        trades.HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .HasConstraintName("FK_trades_users_user_id")
            .OnDelete(DeleteBehavior.Cascade);
        trades.HasIndex(t => new { t.ConnectedAccountId, t.ExternalTradeId })
            .IsUnique()
            .HasDatabaseName("ux_trades_connected_account_external");
        trades.HasIndex(t => new { t.UserId, t.OpenedAtUtc })
            .IsDescending(false, true)
            .HasFilter("\"deleted_at_utc\" IS NULL")
            .HasDatabaseName("ix_trades_user_opened_at");
        trades.HasIndex(t => t.ConnectedAccountId).HasDatabaseName("ix_trades_connected_account_id");

        var tradeFills = modelBuilder.Entity<TradeFillRecord>();
        tradeFills.ToTable("trade_fills");
        tradeFills.HasKey(f => f.Id);
        tradeFills.Property(f => f.Id).HasColumnName("id");
        tradeFills.Property(f => f.TradeId).HasColumnName("trade_id").IsRequired();
        tradeFills.Property(f => f.ExternalFillId).HasColumnName("external_fill_id").HasMaxLength(128);
        tradeFills.Property(f => f.FillKind).HasColumnName("fill_kind").HasMaxLength(16).IsRequired();
        tradeFills.Property(f => f.Volume).HasColumnName("volume").HasPrecision(20, 8).IsRequired();
        tradeFills.Property(f => f.Price).HasColumnName("price").HasPrecision(20, 8).IsRequired();
        tradeFills.Property(f => f.FilledAtUtc).HasColumnName("filled_at_utc").IsRequired();
        tradeFills.Property(f => f.RealizedPnl).HasColumnName("realized_pnl").HasPrecision(20, 8);
        tradeFills.Property(f => f.Commission).HasColumnName("commission").HasPrecision(20, 8);
        tradeFills.Property(f => f.Swap).HasColumnName("swap").HasPrecision(20, 8);
        tradeFills.Property(f => f.RawPayload).HasColumnName("raw_payload").HasColumnType("jsonb");
        tradeFills.Property(f => f.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        tradeFills.HasOne(f => f.Trade)
            .WithMany(t => t.Fills)
            .HasForeignKey(f => f.TradeId)
            .HasConstraintName("FK_trade_fills_trades_trade_id")
            .OnDelete(DeleteBehavior.Cascade);
        tradeFills.HasIndex(f => new { f.TradeId, f.ExternalFillId })
            .IsUnique()
            .HasFilter("\"external_fill_id\" IS NOT NULL")
            .HasDatabaseName("ux_trade_fills_trade_external");
        tradeFills.HasIndex(f => new { f.TradeId, f.FilledAtUtc }).HasDatabaseName("ix_trade_fills_trade_filled_at");

        var journalEntries = modelBuilder.Entity<JournalEntryRecord>();
        journalEntries.ToTable("journal_entries", table =>
        {
            table.HasCheckConstraint(
                "CK_journal_entries_rating_range",
                "\"rating\" IS NULL OR (\"rating\" >= 1 AND \"rating\" <= 5)");
        });
        journalEntries.HasKey(e => e.Id);
        journalEntries.Property(e => e.Id).HasColumnName("id");
        journalEntries.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
        journalEntries.Property(e => e.EntryKind).HasColumnName("entry_kind").HasMaxLength(16).IsRequired();
        journalEntries.Property(e => e.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        journalEntries.Property(e => e.ReviewPeriod).HasColumnName("review_period").HasMaxLength(16);
        journalEntries.Property(e => e.PeriodStartUtc).HasColumnName("period_start_utc");
        journalEntries.Property(e => e.PeriodEndUtc).HasColumnName("period_end_utc");
        journalEntries.Property(e => e.Rating).HasColumnName("rating");
        journalEntries.Property(e => e.Summary).HasColumnName("summary");
        journalEntries.Property(e => e.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        journalEntries.Property(e => e.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        journalEntries.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .HasConstraintName("FK_journal_entries_users_user_id")
            .OnDelete(DeleteBehavior.Cascade);
        journalEntries.HasIndex(e => new { e.UserId, e.CreatedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("ix_journal_entries_user_created_at");

        var entryTrades = modelBuilder.Entity<JournalEntryTradeRecord>();
        entryTrades.ToTable("journal_entry_trades");
        entryTrades.HasKey(l => new { l.JournalEntryId, l.TradeId });
        entryTrades.Property(l => l.JournalEntryId).HasColumnName("journal_entry_id");
        entryTrades.Property(l => l.TradeId).HasColumnName("trade_id");
        entryTrades.Property(l => l.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        entryTrades.HasOne(l => l.JournalEntry)
            .WithMany(e => e.TradeLinks)
            .HasForeignKey(l => l.JournalEntryId)
            .HasConstraintName("FK_journal_entry_trades_journal_entries_journal_entry_id")
            .OnDelete(DeleteBehavior.Cascade);
        entryTrades.HasOne(l => l.Trade)
            .WithMany(t => t.EntryLinks)
            .HasForeignKey(l => l.TradeId)
            .HasConstraintName("FK_journal_entry_trades_trades_trade_id")
            .OnDelete(DeleteBehavior.NoAction);
        entryTrades.HasIndex(l => l.TradeId).HasDatabaseName("ix_journal_entry_trades_trade_id");

        var tags = modelBuilder.Entity<JournalTagRecord>();
        tags.ToTable("journal_tags");
        tags.HasKey(t => t.Id);
        tags.Property(t => t.Id).HasColumnName("id");
        tags.Property(t => t.UserId).HasColumnName("user_id").IsRequired();
        tags.Property(t => t.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
        tags.Property(t => t.NormalizedName).HasColumnName("normalized_name").HasMaxLength(80).IsRequired();
        tags.Property(t => t.Kind).HasColumnName("kind").HasMaxLength(16).IsRequired();
        tags.Property(t => t.Color).HasColumnName("color").HasMaxLength(20);
        tags.Property(t => t.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        tags.HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .HasConstraintName("FK_journal_tags_users_user_id")
            .OnDelete(DeleteBehavior.Cascade);
        tags.HasIndex(t => new { t.UserId, t.Kind, t.NormalizedName })
            .IsUnique()
            .HasDatabaseName("ux_journal_tags_user_kind_normalized");

        var entryTags = modelBuilder.Entity<JournalEntryTagRecord>();
        entryTags.ToTable("journal_entry_tags");
        entryTags.HasKey(l => new { l.JournalEntryId, l.TagId });
        entryTags.Property(l => l.JournalEntryId).HasColumnName("journal_entry_id");
        entryTags.Property(l => l.TagId).HasColumnName("tag_id");
        entryTags.Property(l => l.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        entryTags.HasOne(l => l.JournalEntry)
            .WithMany(e => e.EntryTags)
            .HasForeignKey(l => l.JournalEntryId)
            .HasConstraintName("FK_journal_entry_tags_journal_entries_journal_entry_id")
            .OnDelete(DeleteBehavior.Cascade);
        entryTags.HasOne(l => l.Tag)
            .WithMany(t => t.EntryTags)
            .HasForeignKey(l => l.TagId)
            .HasConstraintName("FK_journal_entry_tags_journal_tags_tag_id")
            .OnDelete(DeleteBehavior.Cascade);
        entryTags.HasIndex(l => l.TagId).HasDatabaseName("ix_journal_entry_tags_tag_id");

        var notes = modelBuilder.Entity<JournalNoteRecord>();
        notes.ToTable("journal_notes");
        notes.HasKey(n => n.Id);
        notes.Property(n => n.Id).HasColumnName("id");
        notes.Property(n => n.JournalEntryId).HasColumnName("journal_entry_id").IsRequired();
        notes.Property(n => n.UserId).HasColumnName("user_id").IsRequired();
        notes.Property(n => n.Body).HasColumnName("body").IsRequired();
        notes.Property(n => n.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        notes.Property(n => n.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        notes.HasOne(n => n.JournalEntry)
            .WithMany(e => e.Notes)
            .HasForeignKey(n => n.JournalEntryId)
            .HasConstraintName("FK_journal_notes_journal_entries_journal_entry_id")
            .OnDelete(DeleteBehavior.Cascade);
        notes.HasOne<User>()
            .WithMany()
            .HasForeignKey(n => n.UserId)
            .HasConstraintName("FK_journal_notes_users_user_id")
            .OnDelete(DeleteBehavior.Cascade);
        notes.HasIndex(n => new { n.JournalEntryId, n.CreatedAtUtc }).HasDatabaseName("ix_journal_notes_entry_created_at");
        notes.HasIndex(n => n.UserId).HasDatabaseName("ix_journal_notes_user_id");

        var attachments = modelBuilder.Entity<JournalAttachmentRecord>();
        attachments.ToTable("journal_attachments", table =>
        {
            table.HasCheckConstraint(
                "CK_journal_attachments_size_bytes_positive",
                "\"size_bytes\" > 0");
        });
        attachments.HasKey(a => a.Id);
        attachments.Property(a => a.Id).HasColumnName("id");
        attachments.Property(a => a.JournalEntryId).HasColumnName("journal_entry_id").IsRequired();
        attachments.Property(a => a.UserId).HasColumnName("user_id").IsRequired();
        attachments.Property(a => a.FileName).HasColumnName("file_name").HasMaxLength(255).IsRequired();
        attachments.Property(a => a.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        attachments.Property(a => a.SizeBytes).HasColumnName("size_bytes").IsRequired();
        attachments.Property(a => a.Content).HasColumnName("content").IsRequired();
        attachments.Property(a => a.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        attachments.HasOne(a => a.JournalEntry)
            .WithMany(e => e.Attachments)
            .HasForeignKey(a => a.JournalEntryId)
            .HasConstraintName("FK_journal_attachments_journal_entries_journal_entry_id")
            .OnDelete(DeleteBehavior.Cascade);
        attachments.HasOne<User>()
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .HasConstraintName("FK_journal_attachments_users_user_id")
            .OnDelete(DeleteBehavior.Cascade);
        attachments.HasIndex(a => a.JournalEntryId).HasDatabaseName("ix_journal_attachments_entry_id");
        attachments.HasIndex(a => a.UserId).HasDatabaseName("ix_journal_attachments_user_id");

        return modelBuilder;
    }
}
