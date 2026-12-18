using Microsoft.EntityFrameworkCore;
using MyBackend.Models;
using MyBackend.Modules.Calendar.Infrastructure;
using MyBackend.Modules.Events.Infrastructure;

namespace MyBackend.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.ApplyCalendarStorage();
        modelBuilder.ApplyEventsStorage();
    }
}