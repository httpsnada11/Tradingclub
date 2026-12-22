# Events UX Improvement Roadmap & Phased Implementation Plan

## Phase 1 — Critical UX Improvements
- [x] **UX-02 — Customer Registration Safety (`apps/customer-web`)**
  - Clear cancellation confirmation modal.
  - Warn that the seat will be released and re-registration is unavailable in v1.
  - Separate **Keep Registration** and **Confirm Cancellation** actions.
- [x] **UX-06 — Admin Destructive Action Safety (`apps/admin-web`)**
  - Action-specific confirmation dialogs for **Cancel Event** (cascades to active registrations) and **Delete Session**.

## Phase 2 — High-Priority UX Improvements
- [x] **UX-07 — Admin Event Scheduling Form (`apps/admin-web`)**
  - Date/time pickers, searchable IANA timezone selector, local-time preview, and internal UTC conversion.
- [x] **UX-03 — Customer Event Discovery (`apps/customer-web`)**
  - Search by title, separate **Event Type** (`webinar`, `live`, `meetup`) & **Delivery Mode** (`online`, `in_person`, `hybrid`) filters, clear-all filters, result count, and empty state.
- [x] **UX-04 — Join Session Experience (`apps/customer-web`)**
  - Show contextual **Join Session** link for registered users only when a valid URL exists; display session date/time & timezone.
- [x] **UX-08 — Admin Feedback System (`apps/admin-web`)**
  - Success/error notifications for create, publish, cancel, session update, and attendance update; loading states to prevent double-submit.

## Phase 3 — Medium-Priority UX Improvements
- [x] **UX-05 — Registration State Reliability (`apps/customer-web`)**
  - Remove `setTimeout(..., 300)` refresh; chain refreshes on observable completion.
- [x] **UX-09 — Admin Inline Session Editing (`apps/admin-web`)**
  - Inline **Edit** action on session rows with prefilled values, validation, Save/Cancel, and feedback.

## Phase 4 — Low-Priority UX Enhancements
- [x] **UX-10 — Smart Slug Generation (`apps/admin-web`)**
  - Auto-generate editable `slug` from `title` when creating a new event.


Rules before implementation
1. No unnecessary backend changes or database migrations.
2. Preserve existing API contracts.
3. Follow existing Angular Signals, RxJS and OnPush conventions.
4. Reuse existing UI components where appropriate.
5. Don't rewrite entire components for small improvements.
6. Test customer and admin flows after each ticket.
7. Build successfully before closing each ticket.
8. Keep completed tickets separate from work in progress.