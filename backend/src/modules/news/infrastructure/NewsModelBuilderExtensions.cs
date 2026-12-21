using Microsoft.EntityFrameworkCore;
using MyBackend.Modules.News.Domain;

namespace MyBackend.Modules.News.Infrastructure;

public static class NewsModelBuilderExtensions
{
    public static ModelBuilder ApplyNewsStorage(this ModelBuilder modelBuilder)
    {
        var source = modelBuilder.Entity<NewsSource>();
        source.ToTable(NewsSchema.Sources, NewsSchema.Schema);
        source.HasKey(x => x.Id);
        source.Property(x => x.Id).HasColumnName("id");
        source.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
        source.Property(x => x.Handle).HasColumnName("handle").HasMaxLength(80).IsRequired();
        source.Property(x => x.AvatarUrl).HasColumnName("avatar_url").HasMaxLength(500);
        source.Property(x => x.Enabled).HasColumnName("enabled").HasDefaultValue(true);
        source.HasIndex(x => x.Handle).IsUnique();

        var item = modelBuilder.Entity<NewsItem>();
        item.ToTable(NewsSchema.Items, NewsSchema.Schema);
        item.HasKey(x => x.Id);
        item.Property(x => x.Id).HasColumnName("id");
        item.Property(x => x.SourceId).HasColumnName("source_id");
        item.Property(x => x.TitleEn).HasColumnName("title_en").HasMaxLength(500).IsRequired();
        item.Property(x => x.TitleEs).HasColumnName("title_es").HasMaxLength(500);
        item.Property(x => x.Summary).HasColumnName("summary").HasMaxLength(280);
        item.Property(x => x.Url).HasColumnName("url").HasMaxLength(1000).IsRequired();
        item.Property(x => x.ImageUrl).HasColumnName("image_url").HasMaxLength(1000);
        item.Property(x => x.PublishedAtUtc).HasColumnName("published_at_utc");
        item.Property(x => x.Category).HasColumnName("category").HasMaxLength(40).IsRequired();
        item.PrimitiveCollection(x => x.Tickers)
            .HasColumnName("tickers")
            .HasColumnType("text[]");
        item.Property(x => x.UrlHash).HasColumnName("url_hash").HasMaxLength(64).IsRequired();
        item.Property(x => x.ExternalId).HasColumnName("external_id").HasMaxLength(80);
        item.HasIndex(x => x.UrlHash).IsUnique();
        item.HasIndex(x => x.ExternalId).IsUnique().HasFilter("\"external_id\" IS NOT NULL");
        item.HasIndex(x => x.PublishedAtUtc);
        item.HasIndex(x => x.Category);
        item.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Cascade);

        var saved = modelBuilder.Entity<SavedNewsItem>();
        saved.ToTable(NewsSchema.Saved, NewsSchema.Schema);
        saved.HasKey(x => new { x.UserId, x.NewsItemId });
        saved.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100);
        saved.Property(x => x.NewsItemId).HasColumnName("news_item_id");
        saved.Property(x => x.SavedAtUtc).HasColumnName("saved_at_utc");
        saved.HasIndex(x => new { x.UserId, x.SavedAtUtc });
        saved.HasOne(x => x.NewsItem).WithMany().HasForeignKey(x => x.NewsItemId).OnDelete(DeleteBehavior.Cascade);

        return modelBuilder;
    }
}
