using Microsoft.AspNetCore.Http.Features;
using MyBackend.Modules.Journal.Application;
using MyBackend.Shared.Security;

namespace MyBackend.Modules.Journal.Api.Customer;

public static class JournalCustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerJournalApi(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/journal/trades")
            .WithTags("Journal")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        group.MapGet("", ListTrades);
        group.MapGet("/{tradeId:guid}", GetTrade);
        group.MapPost("", CreateManualTrade);
        group.MapPut("/{tradeId:guid}", UpdateManualTrade);
        group.MapDelete("/{tradeId:guid}", DeleteManualTrade);

        var entriesGroup = app
            .MapGroup("/api/journal/entries")
            .WithTags("Journal")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        entriesGroup.MapGet("", ListEntries);
        entriesGroup.MapGet("/{entryId:guid}", GetEntry);
        entriesGroup.MapPost("", CreateEntry);
        entriesGroup.MapPut("/{entryId:guid}", UpdateEntry);
        entriesGroup.MapDelete("/{entryId:guid}", DeleteEntry);
        entriesGroup.MapGet("/{entryId:guid}/trades", ListLinkedTrades);
        entriesGroup.MapPut("/{entryId:guid}/trades", ReplaceEntryTrades);
        entriesGroup.MapPost("/{entryId:guid}/trades/{tradeId:guid}", LinkTrade);
        entriesGroup.MapDelete("/{entryId:guid}/trades/{tradeId:guid}", UnlinkTrade);
        entriesGroup.MapGet("/{entryId:guid}/notes", ListNotes);
        entriesGroup.MapGet("/{entryId:guid}/notes/{noteId:guid}", GetNote);
        entriesGroup.MapPost("/{entryId:guid}/notes", CreateNote);
        entriesGroup.MapPut("/{entryId:guid}/notes/{noteId:guid}", UpdateNote);
        entriesGroup.MapDelete("/{entryId:guid}/notes/{noteId:guid}", DeleteNote);
        entriesGroup.MapGet("/{entryId:guid}/tags", ListEntryTags);
        entriesGroup.MapPost("/{entryId:guid}/tags/{tagId:guid}", AssignTag);
        entriesGroup.MapDelete("/{entryId:guid}/tags/{tagId:guid}", RemoveTag);
        entriesGroup.MapGet("/{entryId:guid}/attachments", ListAttachments);
        entriesGroup.MapGet("/{entryId:guid}/attachments/{attachmentId:guid}", DownloadAttachment);
        entriesGroup.MapPost("/{entryId:guid}/attachments", UploadAttachment)
            .DisableAntiforgery()
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(JournalService.MaxAttachmentSizeBytes + 128 * 1024));
        entriesGroup.MapDelete("/{entryId:guid}/attachments/{attachmentId:guid}", DeleteAttachment);

        var tagsGroup = app
            .MapGroup("/api/journal/tags")
            .WithTags("Journal")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        tagsGroup.MapGet("", ListTags);
        tagsGroup.MapPost("", CreateTag);
        tagsGroup.MapPut("/{tagId:guid}", UpdateTag);
        tagsGroup.MapDelete("/{tagId:guid}", DeleteTag);

        var performanceGroup = app
            .MapGroup("/api/journal/performance")
            .WithTags("Journal")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly);

        performanceGroup.MapGet("", GetPerformanceSummary);
        performanceGroup.MapGet("/symbols", GetSymbolPerformance);

        return app;
    }

    private static async Task<IResult> ListTrades(
        ICurrentUser currentUser,
        IJournalService journal,
        string? symbol,
        string? direction,
        string? source,
        int limit = 50,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var items = await journal.ListTradesAsync(currentUser.UserId, symbol, direction, source, limit, offset, cancellationToken);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetTrade(
        Guid tradeId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var trade = await journal.GetTradeAsync(currentUser.UserId, tradeId, cancellationToken);
        return trade is null ? Results.NotFound() : Results.Ok(trade);
    }

    private static async Task<IResult> CreateManualTrade(
        UpsertManualTradeRequest request,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.CreateManualTradeAsync(currentUser.UserId, request, cancellationToken);
        if (result.Status == JournalServiceStatus.ValidationFailed)
        {
            return Results.ValidationProblem(result.Errors!);
        }

        return Results.Created($"/api/journal/trades/{result.Value!.Id}", result.Value);
    }

    private static async Task<IResult> UpdateManualTrade(
        Guid tradeId,
        UpsertManualTradeRequest request,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.UpdateManualTradeAsync(currentUser.UserId, tradeId, request, cancellationToken);
        return result.Status switch
        {
            JournalServiceStatus.Ok => Results.Ok(result.Value),
            JournalServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            JournalServiceStatus.Conflict => Results.Conflict(new { detail = result.Message }),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> DeleteManualTrade(
        Guid tradeId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var status = await journal.DeleteManualTradeAsync(currentUser.UserId, tradeId, cancellationToken);
        return status switch
        {
            JournalServiceStatus.Ok => Results.NoContent(),
            JournalServiceStatus.Conflict => Results.Conflict(new { detail = "Only manual trades can be deleted through this endpoint." }),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> ListEntries(
        ICurrentUser currentUser,
        IJournalService journal,
        string? entryKind,
        int limit = 50,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var items = await journal.ListEntriesAsync(currentUser.UserId, entryKind, limit, offset, cancellationToken);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetEntry(
        Guid entryId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var entry = await journal.GetEntryAsync(currentUser.UserId, entryId, cancellationToken);
        return entry is null ? Results.NotFound() : Results.Ok(entry);
    }

    private static async Task<IResult> CreateEntry(
        UpsertJournalEntryRequest request,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.CreateEntryAsync(currentUser.UserId, request, cancellationToken);
        if (result.Status == JournalServiceStatus.ValidationFailed)
        {
            return Results.ValidationProblem(result.Errors!);
        }

        return Results.Created($"/api/journal/entries/{result.Value!.Id}", result.Value);
    }

    private static async Task<IResult> UpdateEntry(
        Guid entryId,
        UpsertJournalEntryRequest request,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.UpdateEntryAsync(currentUser.UserId, entryId, request, cancellationToken);
        return result.Status switch
        {
            JournalServiceStatus.Ok => Results.Ok(result.Value),
            JournalServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> DeleteEntry(
        Guid entryId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var status = await journal.DeleteEntryAsync(currentUser.UserId, entryId, cancellationToken);
        return status == JournalServiceStatus.Ok ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> ListLinkedTrades(
        Guid entryId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var trades = await journal.ListLinkedTradesAsync(currentUser.UserId, entryId, cancellationToken);
        return trades is null ? Results.NotFound() : Results.Ok(trades);
    }

    private static async Task<IResult> LinkTrade(
        Guid entryId,
        Guid tradeId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.LinkTradeAsync(currentUser.UserId, entryId, tradeId, cancellationToken);
        return result.Status switch
        {
            JournalServiceStatus.Ok => Results.Created($"/api/journal/entries/{entryId}/trades/{tradeId}", result.Value),
            JournalServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            JournalServiceStatus.Conflict => Results.Conflict(new { detail = result.Message }),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> ReplaceEntryTrades(
        Guid entryId,
        ReplaceEntryTradesRequest request,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.ReplaceEntryTradesAsync(currentUser.UserId, entryId, request.TradeIds ?? [], cancellationToken);
        return result.Status switch
        {
            JournalServiceStatus.Ok => Results.Ok(result.Value),
            JournalServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> UnlinkTrade(
        Guid entryId,
        Guid tradeId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var status = await journal.UnlinkTradeAsync(currentUser.UserId, entryId, tradeId, cancellationToken);
        return status == JournalServiceStatus.Ok ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> ListNotes(
        Guid entryId,
        ICurrentUser currentUser,
        IJournalService journal,
        int limit = 50,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var notes = await journal.ListNotesAsync(currentUser.UserId, entryId, limit, offset, cancellationToken);
        return notes is null ? Results.NotFound() : Results.Ok(notes);
    }

    private static async Task<IResult> GetNote(
        Guid entryId,
        Guid noteId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var note = await journal.GetNoteAsync(currentUser.UserId, entryId, noteId, cancellationToken);
        return note is null ? Results.NotFound() : Results.Ok(note);
    }

    private static async Task<IResult> CreateNote(
        Guid entryId,
        UpsertJournalNoteRequest request,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.CreateNoteAsync(currentUser.UserId, entryId, request, cancellationToken);
        return result.Status switch
        {
            JournalServiceStatus.Ok => Results.Created($"/api/journal/entries/{entryId}/notes/{result.Value!.Id}", result.Value),
            JournalServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> UpdateNote(
        Guid entryId,
        Guid noteId,
        UpsertJournalNoteRequest request,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.UpdateNoteAsync(currentUser.UserId, entryId, noteId, request, cancellationToken);
        return result.Status switch
        {
            JournalServiceStatus.Ok => Results.Ok(result.Value),
            JournalServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> DeleteNote(
        Guid entryId,
        Guid noteId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var status = await journal.DeleteNoteAsync(currentUser.UserId, entryId, noteId, cancellationToken);
        return status == JournalServiceStatus.Ok ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> ListTags(
        ICurrentUser currentUser,
        IJournalService journal,
        string? kind,
        int limit = 50,
        int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var tags = await journal.ListTagsAsync(currentUser.UserId, kind, limit, offset, cancellationToken);
        return Results.Ok(tags);
    }

    private static async Task<IResult> CreateTag(
        UpsertJournalTagRequest request,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.CreateTagAsync(currentUser.UserId, request, cancellationToken);
        return result.Status switch
        {
            JournalServiceStatus.Ok => Results.Created($"/api/journal/tags/{result.Value!.Id}", result.Value),
            JournalServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            JournalServiceStatus.Conflict => Results.Conflict(new { detail = result.Message }),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> UpdateTag(
        Guid tagId,
        UpsertJournalTagRequest request,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.UpdateTagAsync(currentUser.UserId, tagId, request, cancellationToken);
        return result.Status switch
        {
            JournalServiceStatus.Ok => Results.Ok(result.Value),
            JournalServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            JournalServiceStatus.Conflict => Results.Conflict(new { detail = result.Message }),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> DeleteTag(
        Guid tagId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var status = await journal.DeleteTagAsync(currentUser.UserId, tagId, cancellationToken);
        return status == JournalServiceStatus.Ok ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> ListEntryTags(
        Guid entryId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var tags = await journal.ListEntryTagsAsync(currentUser.UserId, entryId, cancellationToken);
        return tags is null ? Results.NotFound() : Results.Ok(tags);
    }

    private static async Task<IResult> AssignTag(
        Guid entryId,
        Guid tagId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var result = await journal.AssignTagAsync(currentUser.UserId, entryId, tagId, cancellationToken);
        return result.Status switch
        {
            JournalServiceStatus.Ok => Results.Created($"/api/journal/entries/{entryId}/tags/{tagId}", result.Value),
            JournalServiceStatus.Conflict => Results.Conflict(new { detail = result.Message }),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> RemoveTag(
        Guid entryId,
        Guid tagId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var status = await journal.RemoveTagAsync(currentUser.UserId, entryId, tagId, cancellationToken);
        return status == JournalServiceStatus.Ok ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> ListAttachments(
        Guid entryId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var items = await journal.ListAttachmentsAsync(currentUser.UserId, entryId, cancellationToken);
        return items is null ? Results.NotFound() : Results.Ok(items);
    }

    private static async Task<IResult> DownloadAttachment(
        Guid entryId,
        Guid attachmentId,
        HttpContext httpContext,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var attachment = await journal.GetAttachmentAsync(currentUser.UserId, entryId, attachmentId, cancellationToken);
        if (attachment is null)
        {
            return Results.NotFound();
        }

        httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.File(attachment.Content, attachment.ContentType, fileDownloadName: attachment.FileName);
    }

    private static async Task<IResult> UploadAttachment(
        Guid entryId,
        IFormFile? file,
        HttpContext httpContext,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var maxBodyFeature = httpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (maxBodyFeature is not null && !maxBodyFeature.IsReadOnly)
        {
            maxBodyFeature.MaxRequestBodySize = JournalService.MaxAttachmentSizeBytes + 128 * 1024;
        }

        if (file is null || file.Length == 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["file"] = ["A non-empty file is required."]
            });
        }

        if (file.Length > JournalService.MaxAttachmentSizeBytes)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["file"] = ["File size must not exceed 2 MiB."]
            });
        }

        await using var ms = new MemoryStream();
        await file.CopyToAsync(ms, cancellationToken);
        var content = ms.ToArray();

        var result = await journal.CreateAttachmentAsync(
            currentUser.UserId,
            entryId,
            file.FileName,
            file.ContentType,
            content,
            cancellationToken);

        return result.Status switch
        {
            JournalServiceStatus.Ok => Results.Created($"/api/journal/entries/{entryId}/attachments/{result.Value!.Id}", result.Value),
            JournalServiceStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
            JournalServiceStatus.Conflict => Results.Conflict(new { detail = result.Message }),
            _ => Results.NotFound()
        };
    }

    private static async Task<IResult> DeleteAttachment(
        Guid entryId,
        Guid attachmentId,
        ICurrentUser currentUser,
        IJournalService journal,
        CancellationToken cancellationToken)
    {
        var status = await journal.DeleteAttachmentAsync(currentUser.UserId, entryId, attachmentId, cancellationToken);
        return status == JournalServiceStatus.Ok ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> GetPerformanceSummary(
        ICurrentUser currentUser,
        IJournalService journal,
        string? period,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? symbol,
        string? source,
        string? currency,
        CancellationToken cancellationToken)
    {
        var result = await journal.GetPerformanceSummaryAsync(currentUser.UserId, period, fromUtc, toUtc, symbol, source, currency, cancellationToken);
        return result.Status == JournalServiceStatus.ValidationFailed
            ? Results.ValidationProblem(result.Errors!)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> GetSymbolPerformance(
        ICurrentUser currentUser,
        IJournalService journal,
        string? period,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? source,
        string? currency,
        CancellationToken cancellationToken)
    {
        var result = await journal.GetSymbolPerformanceAsync(currentUser.UserId, period, fromUtc, toUtc, source, currency, cancellationToken);
        return result.Status == JournalServiceStatus.ValidationFailed
            ? Results.ValidationProblem(result.Errors!)
            : Results.Ok(result.Value);
    }
}
