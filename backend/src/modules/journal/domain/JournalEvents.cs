using MyBackend.Shared.Events;

namespace MyBackend.Modules.Journal.Domain;

public sealed record JournalEntryCreatedEvent(Guid EntryId, string EntryKind)
    : IntegrationEvent("journal.entry.created");

public sealed record JournalEntryUpdatedEvent(Guid EntryId, string EntryKind)
    : IntegrationEvent("journal.entry.updated");
