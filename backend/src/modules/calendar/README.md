# Calendar

Owner: Economic calendar and event schedule.

Status: public read contract and in-memory feed exist. HTTP endpoints, admin authoring and real provider integration remain scaffolds.

Public interface: `CalendarModule` exposes `Manifest`, `AddCalendarModule` and `ICalendarFeed`. The dashboard ticker consumes calendar data only through `ICalendarFeed`; it must never import this module's `application`, `domain` or `infrastructure` internals. External calendar providers stay behind ports in `infrastructure`.
