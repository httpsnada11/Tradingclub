using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Modules.StrategiesScanners.Application;
using MyBackend.Modules.StrategiesScanners.Contracts;
using MyBackend.Modules.StrategiesScanners.Infrastructure;
using MyBackend.Shared.Audit;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.StrategiesScanners.Api.Admin;

public sealed record UpsertInstrumentRequest(
    string CanonicalSymbol,
    string DisplayName,
    string AssetClass,
    string BaseCurrency,
    string QuoteCurrency,
    int Digits,
    decimal TickSize,
    decimal ContractSize,
    decimal LotMin,
    decimal LotMax,
    decimal LotStep,
    string? TradingViewSymbol,
    bool IsActive = true);

public sealed record CreateSymbolMappingRequest(
    string SourceSystem,
    string? BrokerServer,
    string ExternalSymbol,
    int Priority = 100);

public sealed record TestResolveRequest(
    string Symbol,
    string? SourceSystem = "mt5",
    string? BrokerServer = null);

public sealed record InstrumentMappingDto(
    Guid Id,
    Guid InstrumentId,
    string SourceSystem,
    string BrokerServer,
    string ExternalSymbol,
    int Priority,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public static class InstrumentAdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminInstrumentApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/instruments")
            .WithTags("Admin Instruments")
            .RequireAuthorization(AuthorizationPolicies.AdminOnly);

        group.MapGet("/", async (AppDbContext db, CancellationToken cancellationToken) =>
        {
            var items = await db.Set<InstrumentRecord>()
                .AsNoTracking()
                .OrderBy(i => i.AssetClass)
                .ThenBy(i => i.CanonicalSymbol)
                .Select(i => ToSummary(i))
                .ToListAsync(cancellationToken);
            return Results.Ok(items);
        });

        group.MapPost("/", async (
            UpsertInstrumentRequest req,
            AppDbContext db,
            IInstrumentCatalog catalog,
            ICurrentUser currentUser,
            IAuditLog auditLog,
            CancellationToken cancellationToken) =>
        {
            var validationError = ValidateInstrument(req);
            if (validationError is not null)
            {
                return Results.BadRequest(new { error = validationError });
            }

            var canonical = InstrumentValidation.NormalizeSymbol(req.CanonicalSymbol);
            var exists = await db.Set<InstrumentRecord>()
                .AnyAsync(i => i.CanonicalSymbol == canonical, cancellationToken);
            if (exists)
            {
                return Results.Conflict(new { error = $"Instrument '{canonical}' already exists." });
            }

            var now = DateTime.UtcNow;
            var record = new InstrumentRecord
            {
                Id = Guid.NewGuid(),
                CanonicalSymbol = canonical,
                DisplayName = req.DisplayName.Trim(),
                AssetClass = InstrumentValidation.NormalizeAssetClass(req.AssetClass),
                BaseCurrency = req.BaseCurrency.Trim().ToUpperInvariant(),
                QuoteCurrency = req.QuoteCurrency.Trim().ToUpperInvariant(),
                Digits = req.Digits,
                TickSize = req.TickSize,
                ContractSize = req.ContractSize,
                LotMin = req.LotMin,
                LotMax = req.LotMax,
                LotStep = req.LotStep,
                TradingViewSymbol = string.IsNullOrWhiteSpace(req.TradingViewSymbol) ? null : req.TradingViewSymbol.Trim(),
                IsActive = req.IsActive,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };

            db.Set<InstrumentRecord>().Add(record);
            await db.SaveChangesAsync(cancellationToken);
            catalog.InvalidateCache();
            auditLog.Record(currentUser.UserId, "instrument.created", canonical, new Dictionary<string, string?>
            {
                ["instrumentId"] = record.Id.ToString(),
                ["assetClass"] = record.AssetClass,
            });

            return Results.Created($"/api/admin/instruments/{record.Id}", ToSummary(record));
        });

        group.MapPut("/{id:guid}", async (
            Guid id,
            UpsertInstrumentRequest req,
            AppDbContext db,
            IInstrumentCatalog catalog,
            ICurrentUser currentUser,
            IAuditLog auditLog,
            CancellationToken cancellationToken) =>
        {
            var validationError = ValidateInstrument(req);
            if (validationError is not null)
            {
                return Results.BadRequest(new { error = validationError });
            }

            var record = await db.Set<InstrumentRecord>()
                .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
            if (record is null)
            {
                return Results.NotFound(new { error = "Instrument not found." });
            }

            var canonical = InstrumentValidation.NormalizeSymbol(req.CanonicalSymbol);
            var duplicate = await db.Set<InstrumentRecord>()
                .AnyAsync(i => i.Id != id && i.CanonicalSymbol == canonical, cancellationToken);
            if (duplicate)
            {
                return Results.Conflict(new { error = $"Instrument '{canonical}' already exists." });
            }

            record.CanonicalSymbol = canonical;
            record.DisplayName = req.DisplayName.Trim();
            record.AssetClass = InstrumentValidation.NormalizeAssetClass(req.AssetClass);
            record.BaseCurrency = req.BaseCurrency.Trim().ToUpperInvariant();
            record.QuoteCurrency = req.QuoteCurrency.Trim().ToUpperInvariant();
            record.Digits = req.Digits;
            record.TickSize = req.TickSize;
            record.ContractSize = req.ContractSize;
            record.LotMin = req.LotMin;
            record.LotMax = req.LotMax;
            record.LotStep = req.LotStep;
            record.TradingViewSymbol = string.IsNullOrWhiteSpace(req.TradingViewSymbol) ? null : req.TradingViewSymbol.Trim();
            record.IsActive = req.IsActive;
            record.UpdatedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync(cancellationToken);
            catalog.InvalidateCache();
            auditLog.Record(currentUser.UserId, "instrument.updated", canonical, new Dictionary<string, string?>
            {
                ["instrumentId"] = record.Id.ToString(),
                ["isActive"] = record.IsActive.ToString(),
            });

            return Results.Ok(ToSummary(record));
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            AppDbContext db,
            IInstrumentCatalog catalog,
            ICurrentUser currentUser,
            IAuditLog auditLog,
            CancellationToken cancellationToken) =>
        {
            var record = await db.Set<InstrumentRecord>()
                .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
            if (record is null)
            {
                return Results.NotFound(new { error = "Instrument not found." });
            }

            record.IsActive = false;
            record.UpdatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            catalog.InvalidateCache();
            auditLog.Record(currentUser.UserId, "instrument.deactivated", record.CanonicalSymbol, new Dictionary<string, string?>
            {
                ["instrumentId"] = record.Id.ToString(),
            });

            return Results.Ok(ToSummary(record));
        });

        group.MapGet("/{id:guid}/mappings", async (
            Guid id,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            var exists = await db.Set<InstrumentRecord>().AnyAsync(i => i.Id == id, cancellationToken);
            if (!exists)
            {
                return Results.NotFound(new { error = "Instrument not found." });
            }

            var items = await db.Set<InstrumentSymbolMappingRecord>()
                .AsNoTracking()
                .Where(m => m.InstrumentId == id)
                .OrderBy(m => m.SourceSystem)
                .ThenBy(m => m.Priority)
                .ThenBy(m => m.ExternalSymbol)
                .Select(m => new InstrumentMappingDto(
                    m.Id,
                    m.InstrumentId,
                    m.SourceSystem,
                    m.BrokerServer,
                    m.ExternalSymbol,
                    m.Priority,
                    m.IsActive,
                    m.CreatedAtUtc,
                    m.UpdatedAtUtc))
                .ToListAsync(cancellationToken);

            return Results.Ok(items);
        });

        group.MapPost("/{id:guid}/mappings", async (
            Guid id,
            CreateSymbolMappingRequest req,
            AppDbContext db,
            IInstrumentCatalog catalog,
            ICurrentUser currentUser,
            IAuditLog auditLog,
            CancellationToken cancellationToken) =>
        {
            var instrument = await db.Set<InstrumentRecord>()
                .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
            if (instrument is null)
            {
                return Results.NotFound(new { error = "Instrument not found." });
            }

            var source = InstrumentValidation.NormalizeSourceSystem(req.SourceSystem);
            if (!InstrumentValidation.AllowedSourceSystems.Contains(source))
            {
                return Results.BadRequest(new { error = $"Unsupported sourceSystem '{req.SourceSystem}'." });
            }

            var external = InstrumentValidation.NormalizeSymbol(req.ExternalSymbol);
            if (external.Length == 0 || external.Length > 64)
            {
                return Results.BadRequest(new { error = "externalSymbol must be between 1 and 64 characters." });
            }

            if (req.Priority < 0)
            {
                return Results.BadRequest(new { error = "priority must be >= 0." });
            }

            var broker = InstrumentValidation.NormalizeBrokerServer(req.BrokerServer);
            if (broker.Length > 120)
            {
                return Results.BadRequest(new { error = "brokerServer must be <= 120 characters." });
            }

            var exists = await db.Set<InstrumentSymbolMappingRecord>()
                .AnyAsync(m =>
                    m.SourceSystem == source
                    && m.BrokerServer == broker
                    && m.ExternalSymbol == external, cancellationToken);
            if (exists)
            {
                return Results.Conflict(new { error = $"Mapping '{source}:{broker}:{external}' already exists." });
            }

            var now = DateTime.UtcNow;
            var mapping = new InstrumentSymbolMappingRecord
            {
                Id = Guid.NewGuid(),
                InstrumentId = id,
                SourceSystem = source,
                BrokerServer = broker,
                ExternalSymbol = external,
                Priority = req.Priority,
                IsActive = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };

            db.Set<InstrumentSymbolMappingRecord>().Add(mapping);
            await db.SaveChangesAsync(cancellationToken);
            catalog.InvalidateCache();
            auditLog.Record(currentUser.UserId, "instrument.mapping.created", $"{instrument.CanonicalSymbol}:{external}", new Dictionary<string, string?>
            {
                ["mappingId"] = mapping.Id.ToString(),
                ["sourceSystem"] = source,
                ["brokerServer"] = broker,
            });

            return Results.Created(
                $"/api/admin/instruments/{id}/mappings/{mapping.Id}",
                new InstrumentMappingDto(
                    mapping.Id,
                    mapping.InstrumentId,
                    mapping.SourceSystem,
                    mapping.BrokerServer,
                    mapping.ExternalSymbol,
                    mapping.Priority,
                    mapping.IsActive,
                    mapping.CreatedAtUtc,
                    mapping.UpdatedAtUtc));
        });

        group.MapDelete("/{id:guid}/mappings/{mappingId:guid}", async (
            Guid id,
            Guid mappingId,
            AppDbContext db,
            IInstrumentCatalog catalog,
            ICurrentUser currentUser,
            IAuditLog auditLog,
            CancellationToken cancellationToken) =>
        {
            var mapping = await db.Set<InstrumentSymbolMappingRecord>()
                .FirstOrDefaultAsync(m => m.Id == mappingId && m.InstrumentId == id, cancellationToken);
            if (mapping is null)
            {
                return Results.NotFound(new { error = "Symbol mapping not found." });
            }

            db.Set<InstrumentSymbolMappingRecord>().Remove(mapping);
            await db.SaveChangesAsync(cancellationToken);
            catalog.InvalidateCache();
            auditLog.Record(currentUser.UserId, "instrument.mapping.deleted", mapping.ExternalSymbol, new Dictionary<string, string?>
            {
                ["instrumentId"] = id.ToString(),
                ["mappingId"] = mappingId.ToString(),
            });

            return Results.NoContent();
        });

        group.MapPost("/test-resolve", async (
            TestResolveRequest req,
            IInstrumentCatalog catalog,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(req.Symbol))
            {
                return Results.BadRequest(new { error = "symbol is required." });
            }

            var normalizedSource = InstrumentValidation.NormalizeSourceSystem(req.SourceSystem);
            if (!InstrumentValidation.AllowedSourceSystems.Contains(normalizedSource))
            {
                return Results.BadRequest(new { error = $"Unsupported sourceSystem '{req.SourceSystem}'." });
            }

            var resolved = await catalog.ResolveAsync(
                req.Symbol,
                normalizedSource,
                req.BrokerServer,
                cancellationToken);

            return resolved is null
                ? Results.NotFound(new { error = $"Symbol '{req.Symbol.Trim()}' could not be resolved." })
                : Results.Ok(resolved);
        });

        return app;
    }

    private static string? ValidateInstrument(UpsertInstrumentRequest req)
    {
        var canonical = InstrumentValidation.NormalizeSymbol(req.CanonicalSymbol);
        if (canonical.Length == 0 || canonical.Length > 32)
        {
            return "canonicalSymbol must be between 1 and 32 characters.";
        }

        if (string.IsNullOrWhiteSpace(req.DisplayName) || req.DisplayName.Trim().Length > 120)
        {
            return "displayName must be between 1 and 120 characters.";
        }

        if (!InstrumentValidation.AllowedAssetClasses.Contains(InstrumentValidation.NormalizeAssetClass(req.AssetClass)))
        {
            return $"Unsupported assetClass '{req.AssetClass}'.";
        }

        if (string.IsNullOrWhiteSpace(req.BaseCurrency) || req.BaseCurrency.Trim().Length > 16)
        {
            return "baseCurrency is required (max 16 characters).";
        }

        if (string.IsNullOrWhiteSpace(req.QuoteCurrency) || req.QuoteCurrency.Trim().Length > 16)
        {
            return "quoteCurrency is required (max 16 characters).";
        }

        if (!string.IsNullOrWhiteSpace(req.TradingViewSymbol) && req.TradingViewSymbol.Trim().Length > 64)
        {
            return "tradingViewSymbol must be <= 64 characters.";
        }

        if (req.Digits < 0 || req.Digits > 10)
        {
            return "digits must be between 0 and 10.";
        }

        if (req.TickSize <= 0 || req.TickSize > 9_999_999_999m)
        {
            return "tickSize must be > 0 and <= 9999999999.";
        }

        if (req.ContractSize <= 0 || req.ContractSize > 999_999_999_999_999m)
        {
            return "contractSize must be > 0 and <= 999999999999999.";
        }

        if (req.LotMin <= 0 || req.LotStep <= 0 || req.LotMax < req.LotMin || req.LotMax > 999_999_999_999m)
        {
            return "lotMin and lotStep must be > 0, lotMax must be >= lotMin and <= 999999999999.";
        }

        return null;
    }

    private static InstrumentSummary ToSummary(InstrumentRecord i) => new(
        i.Id,
        i.CanonicalSymbol,
        i.DisplayName,
        i.AssetClass,
        i.BaseCurrency,
        i.QuoteCurrency,
        i.Digits,
        i.TickSize,
        i.ContractSize,
        i.LotMin,
        i.LotMax,
        i.LotStep,
        i.TradingViewSymbol,
        i.IsActive);
}
