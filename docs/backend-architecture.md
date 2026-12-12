# Backend architecture

This document describes how the ASP.NET Core Web API
(`backend/WorkoutLogAPI/WorkoutLogAPI`) is put together: project layout,
request pipeline, layering conventions, and authentication/security design.
For the database schema itself, see [`database-design.md`](database-design.md).
For a per-endpoint reference, see [`api-reference.md`](api-reference.md).

## Stack

- **.NET 10** / ASP.NET Core Web API.
- **EF Core 10** with **Npgsql** for Postgres access.
- **JWT bearer authentication**, with the token carried in an `HttpOnly`
  cookie rather than a header (see [Authentication](#authentication) below).
- **BCrypt.Net** for password hashing.
- **MailKit** (SMTP) or the **Brevo** transactional email REST API for
  outbound email, selected via configuration.
- **Scalar** (`Scalar.AspNetCore`) serves interactive API docs from the
  OpenAPI document in Development, at `/scalar` — no separate build step
  needed to browse it locally.

## Project layout

```
WorkoutLogAPI/
├── Controllers/     # HTTP endpoints; thin, no direct DB access
├── Services/        # Business logic; talk to WorkoutDbContext directly
├── DTOs/            # Request/response records, one subfolder per feature area
├── Models/          # EF Core entities (see database-design.md)
├── Data/            # WorkoutDbContext + seed data + enum value converters
├── Migrations/      # EF Core migrations
├── Exceptions/      # Custom domain exceptions (business-rule violations)
├── Middleware/      # GlobalExceptionHandler (IExceptionHandler)
├── Validation/      # Custom [ValidationAttribute]s (weight/reps/distance/duration ranges)
├── Constants/       # Shared string/config constants (AppConstants)
├── Enums/           # Shared enums (e.g. WeightUnit, ExerciseType)
├── Extensions/      # Small static helper extension methods
└── Program.cs       # Composition root: DI, middleware pipeline, auth config
```

### Layering: Controller → Service → DbContext

- **Controllers** (`Controllers/`) handle HTTP concerns only: reading the
  authenticated user ID off the JWT claims via a computed `UserId` property
  (backed by `ControllerExtensions.GetUserId`), mapping entities to DTOs, and
  returning the right success status code. They contain no try/catch —
  exceptions propagate up to the global exception handler (see
  [Global exception handling](#global-exception-handling) below) — and no
  logging, since the handler is the single place that logs an exception on
  its way out of the API. They never query `WorkoutDbContext` directly.
- **Services** (`Services/`) hold all business logic and are the only layer
  that talks to `WorkoutDbContext`. They're registered as scoped DI services
  and take the DbContext (and other services) via constructor injection.
  They **throw exceptions** rather than returning result objects/error
  codes — `KeyNotFoundException` for "not found", `InvalidOperationException`
  (or the custom `ConflictException` subclass in `Exceptions/`) for
  business-rule violations, and `UnauthorizedAccessException` for ownership
  violations. Custom exceptions derive from the standard type they most
  resemble (rather than implementing a new hierarchy) so they can still be
  caught generically where that's sufficient. `try`/`catch` blocks inside a
  service are narrowed to wrap only the actual DB/IO call they protect, and
  only exist where the service needs to translate or swallow the exception
  (e.g. a best-effort confirmation email send that shouldn't fail the whole
  request); a bare DB call with nothing to translate or swallow is left
  uncaught and allowed to propagate to the global handler, which logs it
  once.
- **DTOs** (`DTOs/`) are C# `record`s, one subfolder per feature area
  (`Auth`, `Users`, `Exercises`, `Workouts`, `Admin`, `Email`). Each response
  DTO exposes a static `FromX(entity)` factory method that maps from the EF
  entity, keeping mapping logic co-located with the DTO rather than
  scattered across services/controllers. Request validation is declarative,
  using `System.ComponentModel.DataAnnotations` attributes on the record's
  primary constructor parameters (`[param: Required]`, `[param:
  StringLength]`, etc.), plus a few custom attributes in `Validation/` for
  domain-specific numeric ranges (`WeightRangeAttribute`,
  `RepsRangeAttribute`, `DistanceRangeAttribute`, `DurationRangeAttribute`)
  that mirror the same constraints enforced in the
  frontend UI. `SetDto.EffortRating`'s range/step validation is the
  exception — since the rule depends on the parent
  `WorkoutExerciseDto.EffortType` (RPE allows 0.5 steps, RIR must be a whole
  number), it's enforced via `IValidatableObject.Validate` on
  `WorkoutExerciseDto` instead of an attribute, since attributes only see
  the single property they're applied to. That same `Validate` method also
  checks that each set's target-min doesn't exceed its target-max (reps,
  distance, duration, and effort). A separate, later check —
  `WorkoutService.GetExerciseAndSetValidationErrors` — validates that the
  set/exercise's populated fields match what's expected for the exercise's
  `ExerciseType` (e.g. a `Cardio` set can't have `Reps`, a `Reps` set can't
  have `Distance`); it runs as a service-layer check rather than DTO
  attribute validation since it needs to compare several DTOs against each
  other (the exercise's type, its weight/distance units, and every set).

This keeps controllers small and consistent; every action follows the same
shape: get the user ID from the `UserId` property → call one service method
→ map to a DTO → return — with no try/catch at all, since
`GlobalExceptionHandler` turns known exceptions into 4xx responses and
anything else into a logged `500`.

## Request pipeline (`Program.cs`)

Middleware/config is registered in this order:

1. **DbContext, services, JWT auth, authorization policies, CORS** are
   registered with the DI container (see [Authentication](#authentication)).
2. **OpenAPI + Scalar** are mapped only `if (app.Environment.IsDevelopment())`.
3. **`app.SeedDatabaseAsync()`** runs migrations (`Database.MigrateAsync()`)
   and idempotently seeds test users/stock exercises on every startup,
   including in integration tests (see
   [`DatabaseExtensions`](../backend/WorkoutLogAPI/WorkoutLogAPI/Extensions/DatabaseExtensions.cs)).
4. **`UseExceptionHandler()`** — routes any exception that propagates out of
   a later middleware or controller action to `GlobalExceptionHandler` (see
   [Global exception handling](#global-exception-handling) below).
   Registered early, right after seeding, so it covers exceptions thrown by
   every middleware that follows it too, not just controller actions.
5. **No `UseHttpsRedirection()`** — Render terminates TLS at the edge and
   forwards plain HTTP, so redirecting to HTTPS inside the app would create
   an infinite redirect loop.
6. **CORS** (`AllowFrontend` policy) — restricts to configured origins,
   allows credentials (cookies).
7. **CSRF middleware** (inline `app.Use(...)`) — rejects any non-GET/HEAD/
   OPTIONS request that's missing the `X-Requested-With` header. See
   [CSRF protection](#csrf-protection).
8. **`UseAuthentication()` / `UseAuthorization()`**.
9. **`/healthz/live` and `/healthz/ready`** — Minimal API health check
   endpoints (via `Microsoft.Extensions.Diagnostics.HealthChecks`) mapped
   outside `MapControllers()` and before auth, so Render's health checks
   can hit them without a token. `/healthz/live` runs no checks, so it's
   only testing that the process is up and responding; `/healthz/ready`
   runs the EF Core `DbContext` check (tagged `"ready"`) to confirm real
   Postgres connectivity. Render polls `/healthz/live` to gate traffic to
   new instances; the Playwright E2E setup polls `/healthz/ready` before
   running against staging.
10. **`MapControllers()`**.

## Global exception handling

[`GlobalExceptionHandler`](../backend/WorkoutLogAPI/WorkoutLogAPI/Middleware/GlobalExceptionHandler.cs)
(an `IExceptionHandler`, registered via `AddExceptionHandler<T>()` +
`AddProblemDetails()` in `Program.cs`) is the single place that maps an
exception to an HTTP response and logs it, so Controllers and Services don't
duplicate that work or risk logging the same exception twice on its way up.
It maps exception types to status codes via a `switch` expression (order
matters — `ConflictException` is matched before the generic
`InvalidOperationException` arm it derives from):

| Exception type | Status |
| --- | --- |
| `FieldValidationException` | `400` (as a `ValidationProblemDetails` with per-field errors, via `ToModelState()`) |
| `KeyNotFoundException` | `404` |
| `UnauthorizedAccessException` | `403` |
| `ConflictException` | `409` |
| `ArgumentException` | `400` |
| `InvalidOperationException` | `400` |
| anything else | `500` (generic message, not `exception.Message`) |

The response body is `{ title }` (or `{ title, errors }` for
`FieldValidationException`) — matching the shape the frontend's
`extractErrorMessage` already expects. `500`s are logged with `LogError`;
everything else with `LogWarning`. Because this is the only logging site for
exceptions that propagate out of a Service, Service methods don't wrap a
DB/IO call in `try`/`catch` just to log it — a `try`/`catch` only appears in
a Service where it needs to translate the exception into a different type
(e.g. mapping `KeyNotFoundException` to a generic "invalid credentials"
message in `AuthService.AuthenticateUserAsync`, to avoid revealing whether
an email is registered) or deliberately swallow it (e.g. a best-effort
confirmation email that shouldn't fail the whole request if it can't be
sent — those catches keep their own `logger.LogError` call, since the
exception never reaches the handler).

`ConflictException` (`Exceptions/ConflictException.cs`) is the single type
used for all "already exists"/"already in progress" business-rule
violations (duplicate email, duplicate workout title/date, an in-progress
workout already existing, an already-finished workout). It replaced two
narrower exception types that previously existed only so controllers could
customize the error message per catch block; since the message always came
from the string passed into the constructor at the throw site, not the
type itself, one type is sufficient.

## Authentication

Auth is JWT-based, but the token is delivered to the browser as an
**`HttpOnly` cookie** (`workout_auth_token`), not read from
`localStorage`/a header by the frontend. This keeps the token inaccessible
to JavaScript (mitigating XSS token theft) while still using standard JWT
bearer validation on the backend.

```mermaid
sequenceDiagram
    participant Client
    participant API as WorkoutLogAPI
    participant DB as Postgres

    Client->>API: POST /api/auth/login (email, password)
    API->>DB: verify user + bcrypt password hash
    API->>API: JwtService.GenerateToken(user)
    API-->>Client: Set-Cookie: workout_auth_token (HttpOnly), body: UserDto

    Client->>API: GET /api/workouts (Cookie: workout_auth_token, X-Requested-With header)
    API->>API: JwtBearer reads token from cookie (OnMessageReceived)
    API->>DB: check RevokedTokens for jti (OnTokenValidated)
    API->>DB: check PasswordChangedAt vs token iat
    alt token near expiry
        API->>API: mint replacement token (sliding expiration)
        API-->>Client: Set-Cookie: workout_auth_token (refreshed)
    end
    API-->>Client: 200 OK + data
```

Key pieces, all in
[`JwtService`](../backend/WorkoutLogAPI/WorkoutLogAPI/Services/JwtService.cs)
and the `AddJwtBearer` configuration in `Program.cs`:

- **Token extraction from cookie:** `OnMessageReceived` only falls back to
  the cookie if no `Authorization` header is present, so manual testing
  with a bearer header (e.g. via the `.http` file or Scalar) still works.
- **Claims:** `sub` (user ID), `email`, `given_name`, `family_name`,
  `preferred_username` (display name), a custom `is_admin` claim, `jti`
  (unique token ID, used for revocation), and `iat` (issued-at, used to
  invalidate tokens issued before a password change). `MapInboundClaims =
  false` keeps these as their short JWT names instead of ASP.NET's default
  long `ClaimTypes` URIs.
- **Revocation (`revoked_tokens` table):** logging out records the token's
  `jti` as revoked; `OnTokenValidated` rejects any token whose `jti` is in
  that table, even if it hasn't naturally expired.
- **Password-change invalidation:** `OnTokenValidated` also rejects tokens
  issued before `User.PasswordChangedAt`, so resetting a password
  immediately invalidates any tokens issued beforehand.
- **Sliding expiration:** if a valid token has less than
  `Jwt:RefreshThresholdInMinutes` left, `OnTokenValidated` transparently
  mints and re-sets a fresh-cookie token so an active user is never logged
  out mid-session; there is currently no separate `/refresh` endpoint.
- **Account lockout:** `AuthService` locks an account (`IsLocked = true`)
  after 5 consecutive failed login attempts; a locked account must reset
  its password to log in again.
- **Admin authorization:** a `"AdminOnly"` policy
  (`RequireClaim("is_admin", "true")`) protects `AdminController`.
- **Default settings on registration:** `AuthService.CreateUserAsync`
  creates a `UserSettings` row for every new user in the same operation as
  the `User` row, with fixed defaults (theme dark, lbs, meters, RPE, show
  one-rep max) — so `UserSettingsService`/`UserController` never have to
  handle a user with no settings yet.
- **Changing your own password is separate from resetting a forgotten
  one:** `POST /api/auth/change-password` (authenticated, verifies the
  current password) is distinct from the forgot/reset-password flow
  (unauthenticated, token-based). Both ultimately call into
  `EmailService` to send a confirmation email and update
  `PasswordChangedAt`, which — per the password-change invalidation rule
  above — immediately invalidates any JWTs issued before the change,
  including the one the request itself was authenticated with; the
  frontend logs the user out client-side right after a successful change
  to match.

### CSRF protection

Because the auth token lives in a cookie the browser sends automatically,
the API needs separate CSRF protection (a plain cookie alone doesn't prove
the request came from the app's own frontend). `Program.cs` adds inline
middleware that rejects any state-changing request (not GET/HEAD/OPTIONS)
that doesn't include an `X-Requested-With` header. Simple `<form>`
submissions and cross-origin `fetch`/XHR can't set custom headers without
triggering CORS, so this blocks naive cross-site request forgery without
needing a separate CSRF-token handshake. The frontend sets this header on
every mutating request it makes.

### Cookie settings

`JwtService.BuildAuthCookieOptions()` centralizes the cookie flags used
everywhere the token is issued (login, register, sliding refresh):
`HttpOnly = true`, `SameSite = Lax`, `Secure` in all environments except
Development. `SameSite=Lax` (rather than `None`) works because, in
staging/production, the Vercel-hosted frontend proxies `/api/*` to this
backend via `next.config.ts` rewrites, so the browser always sees the
cookie as first-party — avoiding Safari/WebKit's blocking of third-party
`SameSite=None` cookies.

## Other notable design points

- **Enums over the wire:** `WeightUnit` (and other enums) serialize as
  camelCase strings in JSON (`JsonStringEnumConverter` configured in
  `Program.cs`), not integers, so API payloads stay human-readable.
- **Nullable `UserId` = "system" vs. "custom":** `ExerciseController` and
  `ExerciseService` treat `Exercise.UserId == null` as a globally-visible
  system exercise and any other value as a user's private custom exercise;
  every exercise query filters `e.UserId == userId || e.UserId == null`.
- **Ownership checks live in services:** e.g.
  `WorkoutService.GetWorkoutById` throws `UnauthorizedAccessException` if
  the workout's `UserId` doesn't match the caller, keeping the "does this
  resource belong to this user" check next to the query itself rather than
  duplicated in the controller.
- **Whole-tree updates vs. targeted patches:** `PUT /api/workouts/{id}`
  takes the entire `WorkoutDto` tree (workout + exercises + sets) rather
  than patching individual fields or exposing separate endpoints per
  nested resource. `WorkoutService.UpdateWorkout` reconciles the payload
  against the existing entity graph (`SyncExercises`), soft-deleting
  anything missing from it. `PATCH /api/workouts/{id}/finish` is narrow by
  design — it only flips the `finished_at` timestamp and takes no body.
  By contrast, `PATCH /api/users/me` and `PATCH /api/users/me/settings`
  use true JSON merge-patch semantics (`PatchUserDto`/
  `PatchUserSettingsDto`, all fields nullable, `null`/omitted = unchanged)
  — appropriate there since those resources are flat records of
  independent scalar fields rather than an entity graph that needs
  reconciling.
- **Enum value converters are centralized, not per-property:** every enum
  column (`exercise_type`, `weight_unit`, `distance_unit`, `effort_type`,
  `theme`, …) is stored as its lowercase string name via a single generic
  `LowercaseEnumConverter<TEnum>`
  (`Data/Converters/LowercaseEnumConverter.cs`), registered once for every
  enum property through `WorkoutDbContext.ConfigureConventions` rather
  than declared inline on each property — so adding a new enum column
  (like `user_settings.theme`) doesn't require writing another near-
  identical converter.
- **Email-change and password-change confirmations go to the *original*
  address:** `EmailService.SendEmailChangeConfirmationAsync` is sent to
  the account's address *before* the change, not the new one, and
  likewise `SendPasswordChangeConfirmationEmailAsync` goes out after a
  password change. This means an attacker who changes the email/password
  on a compromised account still can't silently cut the real owner out —
  they're notified at the address they still control.
- **Autosave / in-progress workouts:** `workouts.finished_at` (nullable)
  tracks whether a workout is still in progress. The frontend creates a
  workout immediately with only its top-level fields, autosaves
  exercise/set edits via repeated `PUT` calls as the user works out, and
  calls `PATCH /{id}/finish` once done. `WorkoutService.CreateWorkout`
  rejects creating a new workout while the user already has one
  in-progress (`ConflictException`), and
  `GET /api/workouts/active` lets the frontend resume an in-progress
  workout after navigating away and back. See
  [database-design.md](database-design.md#table-reference) for the column
  details.
- **`AdminController`** is gated both by the `AdminOnly` authorization
  policy and by an `AdminEndpoints:HardDeleteTestWorkoutsEnabled`
  configuration flag (disabled in production), since its one endpoint hard
  -deletes data and exists solely to clean up Playwright E2E test runs.
- **Per-exercise setting overrides normalize themselves to avoid
  redundant rows:** `ExerciseSettingsService.UpsertExerciseSettingsAsync`
  rewrites any field in the incoming `ExerciseSettingsRequest` that
  matches the user's current `user_settings` value to `null` before
  saving, so the frontend can submit a full settings object (e.g. a
  "save as default for this exercise" action from the workout editor)
  without first diffing it against the user's global defaults. If this
  reduces an *existing* override to all-`null` fields, the row is deleted
  instead of saved and the method returns `null`; `UserController` maps
  that to `204 No Content` rather than the usual `200`. Creating a
  *brand-new* override that normalizes to all-`null` is rejected instead,
  via `FieldValidationException` → `400 ValidationProblem`, since there's
  no existing row to delete and persisting one would be a pure no-op. See
  [database-design.md](database-design.md#exercise_settings) for the
  normalization rationale and schema.
- **Field/exercise-type compatibility is validated in one shared place:**
  `ExerciseCompatibilityValidator` (a static validator, not a service)
  enforces which settings fields are meaningful for which
  `ExerciseType` (e.g. no `distanceUnit` on `Reps`/`Time`, no
  `weightUnit` on `Cardio`, `Rir` only valid on `Reps`), and is used by
  both `WorkoutService` (validating `WorkoutExerciseDto`) and
  `ExerciseSettingsService` (validating `ExerciseSettingsRequest`), so the
  two call sites can't drift apart on what's considered valid for a given
  exercise type. Validation failures accumulate into a
  `Dictionary<string, List<string>>` via the `AddError` extension method
  (`ValidationErrorExtensions`), then convert to a `ModelStateDictionary`
  via `ToModelState()` (`ModelStateDictionaryExtensions`) so they can flow
  through the same `FieldValidationException` → `ValidationProblem()`
  pipeline as any other field-level validation error.
- **Composition root:** `Program.cs` uses top-level statements but exposes a
  `public partial class Program` at the bottom so
  `WebApplicationFactory<Program>` can boot a real in-process instance of
  the app for integration tests (see `WorkoutLogAPI.Tests/Integration`).
