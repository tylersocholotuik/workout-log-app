# API reference

A reference for the REST API exposed by `backend/WorkoutLogAPI`. For how the
backend is put together internally, see
[`backend-architecture.md`](backend-architecture.md). For interactive,
always-up-to-date docs generated straight from the code, run the API locally
and open `/scalar` (Development only) — this document is a hand-maintained
companion that's easier to skim/link to and covers things Scalar doesn't
(auth headers, cookies, error shapes).

## Base URL & authentication

- All routes are prefixed with `/api` except `/healthz/live` and `/healthz/ready`.
- Auth is a JWT stored in an `HttpOnly` cookie (`workout_auth_token`), set
  automatically by `login`/`register`/`refresh`. There is no separate
  bearer-token flow for browser clients — just send requests with
  credentials included (`fetch(..., { credentials: "include" })`).
- **Every state-changing request** (anything other than `GET`/`HEAD`/
  `OPTIONS`) must include an `X-Requested-With` header (any non-empty
  value) or it's rejected with `403` before it reaches auth/controller
  logic. This is CSRF protection, not authentication — see
  [backend-architecture.md](backend-architecture.md#csrf-protection).
- Endpoints marked 🔒 require a valid, non-revoked token for the cookie's
  user. Endpoints marked 🔒👑 additionally require the token's `is_admin`
  claim to be `true`.
- Error responses are generally `{ "error": "<message>" }`. A few
  legacy/simple endpoints return a plain string or `{ "message": "..." }`
  on success — see each endpoint below.

## Auth — `/api/auth`

| Method | Path | Auth | Description |
|---|---|---|---|
| POST | `/register` | — | Create an account, set the auth cookie, return the new user. |
| POST | `/login` | — | Authenticate, set the auth cookie, return the user. |
| POST | `/logout` | 🔒 | Revoke the current token (`jti`) and clear the auth cookie. |
| POST | `/forgot-password` | — | Email a password reset link if the address is registered. Always `200` — doesn't reveal whether the email exists. |
| POST | `/reset-password` | — | Consume a reset token and set a new password. |
| POST | `/change-password` | 🔒 | Change the current user's password after verifying their current one. |

#### `POST /register`

Request body:
```json
{
  "email": "jane@example.com",
  "firstName": "Jane",
  "lastName": "Doe",
  "displayName": "Jane D.",
  "password": "at-least-6-characters"
}
```
`displayName` is optional (≤ 25 chars). `email` ≤ 255 chars; `firstName`/
`lastName` ≤ 50 chars; `password` 6–100 chars.

- `200 OK` → `{ "user": UserDto }` (see [Shared DTOs](#shared-dtos))
- `400 Bad Request` → `{ "error": "A user with this email already exists" }`

#### `POST /login`

Request body: `{ "email": string, "password": string }`

- `200 OK` → `{ "user": UserDto }`
- `401 Unauthorized` → invalid credentials, **or** account locked after 5
  failed attempts (message explains the lockout and to reset the password)

#### `POST /logout` 🔒

- `200 OK` → `{ "message": "Logged out successfully" }`
- `400 Bad Request` → no/invalid token cookie present

> `GET /me` was removed from this controller — the currently authenticated
> user is now fetched via `GET /api/users/me` (see
> [Users — `/api/users/me`](#users--apiusersme) below), mirroring the
> backend's own `UserController`/`UserService` split.

#### `POST /forgot-password`

Request body: `{ "email": string }`

- Always `200 OK` → `{ "message": "Password reset email sent successfully" }`
  regardless of whether the email is registered (prevents user enumeration).
  The reset link is only actually emailed if the account exists; it expires
  after `PasswordReset:TokenExpirationInMinutes` (default 15 min) and is
  single-use.

#### `POST /reset-password`

Request body: `{ "newPassword": string, "token": string }` (`newPassword`
6–100 chars, `token` is the value from the emailed reset link)

- `200 OK` → `{ "message": "Password has been reset successfully" }`
- `400 Bad Request` → `{ "error": "Invalid or expired password reset token." }`

#### `POST /change-password` 🔒

Request body: `{ "currentPassword": string, "newPassword": string }` (both
6–100 chars)

Verifies `currentPassword` against the stored bcrypt hash, then updates the
password hash and `PasswordChangedAt` (which immediately invalidates any
JWTs issued before this point — see
[Password-change invalidation](backend-architecture.md#authentication)).
Also sends a confirmation email to the account's current address, and does
**not** log the user out server-side — the frontend's `PasswordChangeForm`
calls `logout()` immediately after a successful change instead, to force
re-authentication on this device too.

- `200 OK` → `{ "message": "Password changed successfully" }`
- `400 Bad Request` → `{ "error": "Current password is incorrect" }`
- `404 Not Found` → `{ "error": "User not found." }`

## Users — `/api/users/me` (all endpoints 🔒)

| Method | Path | Description |
|---|---|---|
| GET | `/` | Return the currently authenticated user. Replaces the old `GET /api/auth/me`. |
| GET | `/settings` | Return the currently authenticated user's settings (theme/unit/effort-type preferences). |
| GET | `/settings/exercises` | List every per-exercise setting override the current user has. |
| GET | `/settings/exercises/{exerciseId}` | Get the current user's override for one exercise, or `null` if none exists. |
| PATCH | `/` | Partially update the current user's profile fields. |
| PATCH | `/settings` | Partially update the current user's settings. |
| PUT | `/settings/exercises/{exerciseId}` | Create/update (or delete, if normalized to no-op) the current user's override for one exercise. |
| DELETE | `/settings/exercises/{exerciseId}` | Delete the current user's override for one exercise. |

#### `GET /`

- `200 OK` → `UserDto` (see [Shared DTOs](#shared-dtos))
- `404 Not Found` if the token's user no longer exists

#### `GET /settings`

- `200 OK` → `UserSettingsDto` (see [Shared DTOs](#shared-dtos))
- `404 Not Found` if the token's user no longer exists

#### `PATCH /`

Request body: `PatchUserDto` — all fields optional/nullable (JSON
merge-patch semantics: omitted/`null` = unchanged):
```json
{
  "email": "new@example.com",
  "firstName": "Jane",
  "lastName": "Doe",
  "displayName": "Jane D."
}
```
`email` ≤ 255 chars; `firstName`/`lastName` ≤ 50 chars; `displayName` ≤ 25
chars.

Changing `email` sets `isEmailVerified` back to `false` and sends a
confirmation email to the **original** (pre-change) address rather than
the new one, so an account takeover attempt that changes the email is
still visible to the real owner.

- `200 OK` → `UserDto`
- `404 Not Found` if the user no longer exists
- `409 Conflict` → `{ "error": "A user with this email already exists" }`
  (note: this is a `409` here vs. the `400` returned for the same
  duplicate-email case on `POST /register`)

#### `PATCH /settings`

Request body: `PatchUserSettingsDto` — all fields optional/nullable (JSON
merge-patch semantics: omitted/`null` = unchanged):
```json
{
  "theme": "dark",
  "weightUnit": "lbs",
  "distanceUnit": "meters",
  "effortType": "rpe",
  "showOneRepMax": true
}
```

- `200 OK` → `UserSettingsDto`
- `404 Not Found` if the user's settings row no longer exists

#### `GET /settings/exercises`, `GET /settings/exercises/{exerciseId}`

Per-exercise overrides let a user pin a weight/distance unit, effort
rating type, or "show e1RM" value for one specific exercise, overriding
their global `UserSettingsDto` just for that exercise (`null` fields fall
back to the global default — see
[database-design.md](database-design.md#table-reference)).

- `GET /settings/exercises` → `200 OK` → `ExerciseSettingsResponse[]`
  (every override the user has, one per exercise)
- `GET /settings/exercises/{exerciseId}` → `200 OK` →
  `ExerciseSettingsResponse` **or a literal JSON `null`** if the user has
  no override for that exercise — this is a routine, expected response
  (not every exercise has one), not a `404`. It's deliberately returned as
  a real `200` with a `null` body (not `204`) so the frontend can
  distinguish "no override" from "endpoint succeeded with nothing to
  say"; the frontend resolves effective per-exercise defaults by calling
  this on every exercise add/change.

#### `PUT /settings/exercises/{exerciseId}` 

Request body: `ExerciseSettingsRequest` — all fields nullable, `null`
means "use the user's global default for this field":
```json
{
  "weightUnit": "kg",
  "distanceUnit": null,
  "effortType": "rir",
  "showOneRepMax": null
}
```

Creates the override if none exists, otherwise replaces it. Before
saving, the server **normalizes** the request: any field equal to the
user's current global default is rewritten to `null`, since a value
matching the default doesn't need to be stored as an override. This
means it's safe for the frontend to always submit every field (e.g. a
"save current in-workout settings as the default for this exercise"
action) without manually diffing against the user's defaults first.

- `200 OK` → `ExerciseSettingsResponse` (the override, after normalization)
- `204 No Content` → the request normalized to all-`null` fields on an
  **existing** override (i.e., editing it back to match every global
  default) — the server deletes the row instead of persisting a no-op
  override, and returns no body.
- `400 Bad Request` → `ValidationProblem` (`{ "errors": { field: string[] } }`)
  in two cases:
  - **Incompatible field for the exercise's type** (e.g. a `distanceUnit`
    on a `Reps` exercise, an `effortType` of `"rir"` on a non-`Reps`
    exercise) — see `Validation/ExerciseCompatibilityValidator.cs`.
  - **No-op override on creation**: normalizing an *add* request (no
    existing override) down to all-`null` fields is rejected outright
    (there's nothing to delete, so there's nothing useful to create)
    rather than silently succeeding with no effect.
- `404 Not Found` if the exercise doesn't exist / isn't visible to the user

#### `DELETE /settings/exercises/{exerciseId}`

- `204 No Content` on success
- `404 Not Found` if the user has no override for that exercise

## Workouts — `/api/workouts` (all endpoints 🔒)

Every endpoint scopes results to the authenticated user; a workout owned by
another user is never returned (`404`/`403`, never another user's data).

| Method | Path | Description |
|---|---|---|
| GET | `/` | List the current user's workouts (not deleted), newest date first, with exercises and sets included. |
| GET | `/active` | Get the current user's in-progress workout (`finishedAt` is `null`), if any — powers resuming an autosaved workout. |
| GET | `/{id}` | Get one workout by ID, including its exercises and sets. |
| GET | `/exercise-history/{exerciseId}` | All past logged instances of one exercise across the user's workouts, newest first — powers the "exercise history" view. |
| POST | `/` | Create a workout (with nested exercises/sets in one request). Blocked if the user already has an in-progress workout. |
| PUT | `/{id}` | Replace a workout's fields and reconcile its exercises/sets against the payload (missing ones are removed — hard-deleted while the workout is unfinished, soft-deleted once it's finished). |
| PATCH | `/{id}/finish` | Mark a workout as finished (sets `finishedAt`), allowing a new workout to be created. |
| DELETE | `/{id}` | Delete a workout and all of its exercises/sets — hard-deleted while unfinished, soft-deleted once finished. |

#### `GET /`, `GET /{id}`

- `200 OK` → `WorkoutDto` or `WorkoutDto[]`
- `GET /{id}`: `404 Not Found` if missing/deleted;
  `403 Forbidden` → `{ "error": "You do not have access to this workout" }`
  if it belongs to another user

#### `GET /active`

Used by the frontend to resume an in-progress (autosaved) workout, e.g. on
loading `[workoutId].tsx` or app startup.

- `200 OK` → `WorkoutDto` if the user has an unfinished workout
  (`finishedAt` is `null` and not deleted)
- `204 No Content` → the user has no in-progress workout

#### `GET /exercise-history/{exerciseId}`

- `200 OK` → `ExerciseHistoryDto[]`, e.g.:
```json
[
  {
    "notes": "Felt strong",
    "weightUnit": "lbs",
    "distanceUnit": null,
    "effortType": "rpe",
    "exerciseType": "reps",
    "workout": { "date": "2026-09-20" },
    "sets": [ { "id": 1, "weight": 135, "reps": 5, "effortRating": 8, "exerciseId": 7 } ]
  }
]
```

#### `POST /`, `PUT /{id}`

Request body: `WorkoutDto` (see [Shared DTOs](#shared-dtos)). On create,
`id` is ignored (server-generated); on update, nested exercises/sets
without an `id` are treated as new, and any exercise/set from the current
workout missing from the payload is removed — hard-deleted if the workout
is still unfinished (`finishedAt` is `null`), or soft-deleted if it's
already finished. This keeps the autosave flow (which calls `PUT /{id}`
on every change to an in-progress workout) from leaving a trail of dead
soft-deleted rows behind, while still preserving history for edits made
after a workout is finished.

- `200 OK` (`PUT`) / `201 Created` with `Location` header (`POST`) → `WorkoutDto`
- `409 Conflict` →
  `{ "error": "A workout with the same title and date already exists" }`
  (title + date must be unique per user among non-deleted workouts)
- `409 Conflict` (`POST` only) →
  `{ "error": "You already have an unfinished workout. Please finish it before creating a new one." }`
  — a user can only have one in-progress (`finishedAt == null`) workout at
  a time; finish or delete it before creating another

#### `PATCH /{id}/finish`

Marks a workout as finished by setting `finishedAt` to the current UTC
time. Intended to be called once, after the frontend's autosave flow has
already persisted all exercise/set changes via `PUT /{id}` — this endpoint
only flips the `finishedAt` timestamp and doesn't accept a body.

- `200 OK` → empty body
- `404 Not Found` → `{ "error": "Workout not found" }`
- `403 Forbidden` → `{ "error": "You do not have access to this workout" }`
  if it belongs to another user
- `409 Conflict` → `{ "error": "Workout is already finished" }`

#### `DELETE /{id}`

Hard-deletes the workout (and its exercises/sets) if it's still unfinished;
soft-deletes it if it's already finished (see
[Why soft deletes?](database-design.md#why-soft-deletes)).

- `204 No Content`

## Exercises — `/api/exercises` (all endpoints 🔒)

The exercise catalog is shared: system exercises (seeded, visible to every
user) plus any custom exercises the current user has created.

| Method | Path | Description |
|---|---|---|
| GET | `/` | List all exercises visible to the user (system + own custom), alphabetical, excluding deleted. |
| GET | `/{id}` | Get one exercise by ID (must be a system exercise or owned by the user). |
| POST | `/` | Create a custom exercise owned by the current user. |

#### `POST /`

Request body: `{ "name": string, "exerciseType": string }` (`name` ≤ 100
chars, required; `exerciseType` one of `"reps"`/`"time"`/`"distance"`/
`"cardio"`, required, fixed for the life of the exercise — see
[Why is exercise type stored on exercises, not workout_exercises or sets?](database-design.md#why-is-exercise-type-stored-on-exercises-not-workout_exercises-or-sets))

- `201 Created` → `ExerciseDto`
- Duplicate names (case-insensitive, against system + the user's own
  exercises) currently surface as a generic `500` rather than a `409` —
  worth tightening if you touch this endpoint.

## Admin — `/api/admin` (all endpoints 🔒👑)

| Method | Path | Description |
|---|---|---|
| DELETE | `/workouts` | Hard-delete **all** workouts (and their exercises/sets) for a given user, by email. |

Only enabled when the `AdminEndpoints:HardDeleteTestWorkoutsEnabled`
configuration flag is `true` (development/staging only — disabled in
production). Returns `404 Not Found` if the flag is off, regardless of the
caller's admin status. Used exclusively to clean up state between
Playwright E2E test runs against the shared Test User account.

Request body: `{ "email": string }` → `204 No Content` on success, `404`
if no user has that email.

## Health checks — `/healthz/live`, `/healthz/ready`

| Method | Path | Auth | Description |
|---|---|---|---|
| GET | `/healthz/live` | — | Confirms the process is up and responding. Runs no checks (not DB-dependent). Used by Render to gate traffic to new instances. |
| GET | `/healthz/ready` | — | Confirms the process is up **and** can reach Postgres. Used by the Playwright E2E setup to wait for staging to be fully ready. |

- `200 OK` → plain text `Healthy`
- `503 Service Unavailable` → plain text `Unhealthy` (DB unreachable, `/healthz/ready` only)

Not under `/api`, not subject to CSRF/auth middleware, and intentionally
excluded from `MapControllers()` so they aren't versioned as part of the
public API surface.

## Shared DTOs

These are the JSON shapes referenced above (see
`backend/WorkoutLogAPI/WorkoutLogAPI/DTOs/` for the exact C# records and
validation attributes).

**`UserDto`**
```json
{
  "id": "guid",
  "email": "jane@example.com",
  "firstName": "Jane",
  "lastName": "Doe",
  "displayName": "Jane D.",
  "isAdmin": false
}
```

**`UserSettingsDto`**
```json
{
  "theme": "dark",
  "weightUnit": "lbs",
  "distanceUnit": "meters",
  "effortType": "rpe",
  "showOneRepMax": true
}
```
Created automatically (with these exact defaults) for every new user on
registration. `theme` is `"light"` or `"dark"`; `weightUnit`,
`distanceUnit`, and `effortType` mirror the same enums used on
`WorkoutExerciseDto` below, and seed the defaults applied when adding a new
exercise or changing an exercise's type in the workout editor.

**`ExerciseSettingsResponse`**
```json
{
  "exerciseId": 7,
  "exerciseName": "Barbell Bench Press",
  "exerciseType": "reps",
  "weightUnit": "kg",
  "distanceUnit": null,
  "effortType": null,
  "showOneRepMax": null
}
```
`exerciseName`/`exerciseType` are read from the exercise for display
purposes (e.g. the Exercise Preferences list), not stored on the
override itself. Every settable field is nullable — `null` means "use
the user's global `UserSettingsDto` value for this field", so a response
with every field `null` would mean no override (in practice it's never
returned that way; see the normalize-to-delete behavior under
[`PUT /settings/exercises/{exerciseId}`](#put-settingsexercisesexerciseid)
above).

**`ExerciseSettingsRequest`**
```json
{
  "weightUnit": "kg",
  "distanceUnit": null,
  "effortType": null,
  "showOneRepMax": null
}
```
Same shape as `ExerciseSettingsResponse` minus the read-only `exerciseId`/
`exerciseName`/`exerciseType` fields (the exercise is identified by the
`{exerciseId}` route segment instead).

**`ExerciseDto`**
```json
{ "id": 7, "name": "Barbell Bench Press", "exerciseType": "reps", "userId": null }
```
`userId: null` = system exercise; otherwise the owning user's ID.
`exerciseType` is one of `"reps"`, `"time"`, `"distance"`, or `"cardio"` —
see [Why is exercise type stored on exercises, not workout_exercises or sets?](database-design.md#why-is-exercise-type-stored-on-exercises-not-workout_exercises-or-sets).

**`WorkoutDto`**
```json
{
  "id": "guid",
  "title": "Push Day",
  "userId": "guid",
  "date": "2026-09-20",
  "notes": "optional, \u2264 250 chars",
  "exercises": [ /* WorkoutExerciseDto */ ]
}
```

**`WorkoutExerciseDto`**
```json
{
  "id": 12,
  "notes": "optional, \u2264 100 chars",
  "weightUnit": "lbs",
  "distanceUnit": null,
  "effortType": "rpe",
  "showOneRepMax": true,
  "exerciseId": 7,
  "workoutId": "guid",
  "exercise": { /* ExerciseDto */ },
  "sets": [ /* SetDto */ ]
}
```
`weightUnit` is `"lbs"` or `"kg"`, nullable — `null` for `Cardio`
exercises, which have no weight. `distanceUnit` is `"meters"`,
`"kilometers"`, or `"miles"`, nullable — only populated for `Distance` and
`Cardio` exercises. `effortType` is `"rpe"` or `"rir"` and determines the
range/step validation applied to every set's `effortRating` below (RIR is
only valid on `Reps` exercises). `showOneRepMax` toggles the estimated
one-rep-max display for this specific logged exercise instance (`Reps`
exercises only); unlike the other fields, it's seeded once when the
exercise is added/changed and then edited directly on this
`WorkoutExerciseDto`, not re-resolved from settings afterwards. Which of
`weightUnit`/`distanceUnit` must be set, and which of each set's fields
are allowed, is enforced server-side based on the parent exercise's
`exerciseType` — see `WorkoutService.GetExerciseAndSetValidationErrors`.

**`SetDto`**
```json
{
  "id": 1,
  "weight": 135,
  "reps": 5,
  "distance": null,
  "durationSeconds": null,
  "effortRating": 8,
  "exerciseId": 12,
  "targetRepsMin": 5,
  "targetRepsMax": 8,
  "targetDistanceMin": null,
  "targetDistanceMax": null,
  "targetSecondsMin": null,
  "targetSecondsMax": null,
  "targetEffortMin": 7,
  "targetEffortMax": 9
}
```
Despite the name, `exerciseId` here is the parent `workout_exercises.id`
(see [database-design.md](database-design.md#table-reference)).
Validation: `weight` 0–9999 in steps of 0.5 (`Validation/WeightRangeAttribute.cs`);
`reps`/`targetRepsMin`/`targetRepsMax` share the same range check
(`Validation/RepsRangeAttribute.cs`); `distance`/`targetDistanceMin`/
`targetDistanceMax` are 0–9999 in steps of 0.1
(`Validation/DistanceRangeAttribute.cs`); `durationSeconds`/
`targetSecondsMin`/`targetSecondsMax` are 0–599999 (9999 min 59 sec) and
must be a whole number (`Validation/DurationRangeAttribute.cs`);
`effortRating`, `targetEffortMin`, and `targetEffortMax` are each 0–10, and
must be in steps of 0.5 if the parent `WorkoutExerciseDto.effortType` is
`"rpe"`, or a whole number if `"rir"` — enforced via `WorkoutExerciseDto`'s
`IValidatableObject.Validate` rather than a `[ValidationAttribute]`, since
the rule depends on a sibling field. All of a set's fields are nullable and
optional; the four pairs of target fields don't have to be set in matched
pairs, but if both a min and max are supplied for reps, distance, duration,
or effort, min must not be greater than max (also enforced in
`WorkoutExerciseDto.Validate`). Which fields a set is actually expected to
populate depends on the parent exercise's `exerciseType` (e.g. a `Cardio`
set has no `reps`/`weight`) — see [database-design.md's `sets` table reference](database-design.md#sets)
for the full per-type breakdown.

**`ExerciseHistoryDto`**
```json
{
  "notes": "string?",
  "weightUnit": "lbs",
  "distanceUnit": null,
  "effortType": "rpe",
  "exerciseType": "reps",
  "workout": { "date": "2026-09-20" },
  "sets": [ /* SetDto */ ]
}
```
