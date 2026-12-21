using Microsoft.EntityFrameworkCore;
using MyBackend.Data;

namespace MyBackend.Tests;

internal sealed class TestDbContextFactory(string databaseName) : IDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        return new AppDbContext(options);
    }

    public ValueTask<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(CreateDbContext());
}
