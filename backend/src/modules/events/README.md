# Events

Owner: Club webinars, live sessions and meetups.

## Status (Phase 3 - EF store)
- DB schema applied: `AddEventsModule` migration (`events`, `event_sessions`, `event_registrations`) is in place; no new migration planned for v1.
- Existing infra reused as-is: `infrastructure/EventRecords.cs`, `infrastructure/EventsModelBuilderExtensions.cs`, and `Data/AppDbContext.cs` (`ApplyEventsStorage()`).
- Domain foundation added: `domain/EventEnums.cs`, `domain/EventModels.cs`, `domain/Ports/IEventStore.cs`, `domain/EventStoreExceptions.cs`.
- Contracts/validation/mapping added: `api/customer/EventCustomerContracts.cs`, `api/admin/EventAdminContracts.cs`, `application/EventValidation.cs`, `application/EventMapping.cs`.
- EF store implemented: `infrastructure/EfEventStore.cs` with transactions, event-row locking, enum string persistence, counts/available seats, lifecycle/session/attendance operations, and domain conflict handling.
- Not implemented yet (next phases): application service, customer/admin endpoints, `EventsModule` wiring, and integration tests.

## Boundaries
- Customer endpoints go in `api/customer` (`/api/events`, `CustomerOnly`).
- Admin endpoints go in `api/admin` (`/api/admin/events`, `AdminOnly`).
- Application/domain/infrastructure follow the calendar module pattern; endpoints never return EF entities.
- External ticketing/meeting integrations stay behind ports in `infrastructure`.

## v1 rules (frozen)
- Registration status: `registered|cancelled`; attendance: `pending|attended|no_show` (separate).
- `UNIQUE(event_id, user_id)`; cancelled rows are not recreated in v1 (409).
- Capacity counts only `status=registered`; null capacity = unlimited. Enforce atomically in transaction.
- Session is optional; session must belong to event; session delete blocked when registrations exist (FK RESTRICT).
- `recording_enabled=true` requires consent and stores `recording_consent_at_utc` on registration.
- No Calendar/Auth/user-id changes, no schema/migration changes.
