# First Steps

Owner: Customer onboarding experience.

Status: active.

Public surface:
- `FirstStepsModule` (`Manifest`, `AddFirstStepsModule`, `MapFirstStepsModule`)

Behavior:
- Auto-tracked steps read real DB/module state (`users.is_email_verified`, `IBrokerAccountQuery` MT5 pairing and `Running` heartbeat status).
- Manual acknowledgement steps persist in `first_steps_progress` (unique `(user_id, step_id)`).

Endpoints (`CustomerOnly`):
- `GET /api/first-steps`
- `POST /api/first-steps/steps/{stepId}/acknowledge`
