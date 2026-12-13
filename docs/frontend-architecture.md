# Frontend architecture

This document describes how the Next.js frontend
(`frontend/`) is put together: stack, project layout, rendering/auth model,
and UI/styling conventions. For the backend API it talks to, see
[`backend-architecture.md`](backend-architecture.md) and
[`api-reference.md`](api-reference.md).

## Stack

- **Next.js 16** using the **Pages Router**.
- **React 19**.
- **TypeScript**, strict mode.
- **HeroUI v2** (`@heroui/react`) — the component library providing all
  interactive UI (forms, modals, navbar, tables, toasts, etc.).
- **Tailwind CSS v3** — utility classes + HeroUI's Tailwind plugin
  (`heroui()` in `tailwind.config.ts`) for styling/theming.
- **next-themes** — light/dark mode, persisted and synced with the `class`
  strategy Tailwind's `darkMode: "class"` expects.
- **framer-motion** — peer dependency required by HeroUI's animated
  components (accordions, modals, etc.); not used directly in app code.
- **@iconify/react** — icon set used throughout via `<Icon icon="..." />`.
- **TanStack Query v5** (`@tanstack/react-query`) — server-state caching,
  fetching, and mutations for all API data (see
  [Data fetching & server state](#data-fetching--server-state-tanstack-query)
  below).

> **Version note:** HeroUI is on **v2** and Tailwind is on **v3** — each one
> major version behind latest. When looking up docs or examples, make sure
> you're referencing the **v2 HeroUI docs** (https://www.heroui.com/docs,
> select v2) and **Tailwind v3 docs** (https://v3.tailwindcss.com/), since class names, config shape, and APIs
> differ from v3 HeroUI / v4 Tailwind. See
> [Dependency version strategy](#dependency-version-strategy) below for why,
> and what would be involved in upgrading.

## Project layout

```
frontend/
├── pages/            # Routes (Pages Router: file path = URL path)
│   ├── _app.tsx      # Global providers (HeroUI, theme, auth, settings), NavBar
│   ├── _document.tsx # HTML document shell
│   ├── index.tsx     # Landing page
│   ├── login.tsx     # Combined login/signup page
│   ├── history.tsx   # Workout history list
│   ├── calculator.tsx
│   ├── reset-password.tsx
│   ├── account.tsx   # Account page: Profile / Preferences / Security tabs
│   └── workout/[workoutId].tsx  # Workout editor (dynamic route)
├── components/         # UI components, grouped by feature folder
│   ├── auth/           # AuthProvider, LoginForm, SignupForm, forgot-password modal
│   ├── calculator/     # 1RM calculator form + RPE/RIR table
│   ├── history/        # Workout history list/card
│   ├── shared/         # Cross-feature components (generic ConfirmationModal<T>)
│   ├── user/           # SettingsProvider, ProfileForm, PreferencesForm, PasswordChangeForm
│   ├── workout/        # Workout editor: exercise cards, sets table, modals
│   └── *.tsx           # Shared: NavBar, Footer, LogoutModal
├── lib/
│   ├── api/            # fetch wrappers per backend resource (auth, users, workouts, exercises)
│   ├── factories/       # "empty object" constructors for new Workout/Exercise/Set
│   ├── validation/      # Pure field validators shared across forms (e.g. userValidation.ts)
│   └── queryClient.ts  # Shared TanStack Query client + global error/retry config
├── types/             # Shared TypeScript interfaces, mirroring backend DTOs
│                      # (split by feature area, e.g. auth.ts / user.ts / common.ts —
│                      #  see Types & factories below)
├── utils/             # Pure helper functions (date formatting, 1RM math)
├── icons/             # Hand-written SVG icon components
├── styles/globals.css # Tailwind directives + minor global overrides
├── tailwind.config.ts
├── postcss.config.mjs
└── next.config.ts     # Reverse-proxy rewrite for the backend API (see below)
```

## Data flow: API client layer

All backend calls go through `lib/api/*.ts`, one file per resource
(`auth.ts`, `workouts.ts`, `exercises.ts`), which all share a common
`apiFetch` wrapper (`lib/api/client.ts`):

- Adds the `X-Requested-With` CSRF header the backend's CSRF middleware
  requires on every mutating request (see
  [backend-architecture.md](backend-architecture.md#csrf-protection)).
- Sets `credentials: "include"` so the `HttpOnly` auth cookie is sent.
- On a `401` response, redirects the whole page to `/login` — except for
  a short skip-list of endpoints that need to handle a `401` as normal
  data rather than a global redirect trigger: `/api/auth/login`,
  `/api/auth/register`, `/api/auth/forgot-password`,
  `/api/auth/reset-password`, and `/api/users/me` (the last one is how
  `AuthProvider` probes for an existing session on app load without
  bouncing a logged-out visitor straight to `/login`).

Each resource file resolves the API base URL the same way:

```ts
const API_URL = process.env.NEXT_PUBLIC_API_URL
    ?? (process.env.NODE_ENV === 'production' ? '' : 'http://localhost:5258');
```

- **Locally**, `NEXT_PUBLIC_API_URL` points directly at the backend
  (`http://localhost:5258`) — frontend and backend run on different ports
  but the browser calls the backend directly.
- **In staging/production**, `NEXT_PUBLIC_API_URL` is left unset, so calls
  are made relative to the frontend's own origin (empty string prefix).
  `next.config.ts` then rewrites `/api/:path*` to the real backend URL
  (`BACKEND_API_URL`, a server-side-only env var) so the browser only ever
  talks to one origin. This is required to keep the auth cookie
  same-origin/first-party, since iOS Safari and Chrome-for-iOS (WebKit)
  block third-party cookies by default even with `SameSite=None; Secure` —
  see the comments in `next.config.ts` and
  `JwtService.BuildAuthCookieOptions` in the backend.
- Errors are normalized with `extractErrorMessage` (`lib/api/apiErrors.ts`),
  which understands the three response shapes the ASP.NET backend can
  return: `{ error: string }` (hand-written controller errors), ASP.NET's
  automatic `ValidationProblemDetails` (`{ title, errors: { Field: [...] } }`
  from `[ApiController]` model binding), and a bare `{ title }` fallback.
- `apiErrors.ts` also exports an `ApiError` class (`Error` + a `status`
  field) and a `throwApiError(res, fallback)` helper, for call sites that
  need to branch on the HTTP status rather than just the message - e.g.
  `getWorkout` throws `ApiError` so the workout page can distinguish a
  `403` (someone else's workout) from any other failure.

## Data fetching & server state (TanStack Query)

All server data (workouts, exercises, the current user) is fetched and
cached through **TanStack Query** rather than ad hoc `useEffect` + `fetch`.
A single shared `QueryClient` (`lib/queryClient.ts`) is provided at the
root via `QueryClientProvider` in `_app.tsx`.

**Query keys** are plain arrays matching the resource, e.g. `["workouts"]`
(the history list), `["workout", workoutId]` (a single workout),
`["activeWorkout"]` (the current user's in-progress workout, if any - see
[Autosave](#autosave-workout-editor) below), `["exercises"]`,
`["currentUser"]`. Reads use `useQuery`; writes use `useMutation`.

**Global error handling** lives in `lib/queryClient.ts`:
- `QueryCache`/`MutationCache` both have an `onError` that shows a generic
  error toast (`addToast`) for any query/mutation failure, so individual
  components don't need to each wire up their own failure toast.
- A query/mutation can opt out via `meta: { skipGlobalErrorToast: true }`
  when it already renders its own dedicated error UI (e.g.
  `SelectExerciseModal`'s create-exercise mutation shows the error inline
  on the name field, so the global toast would just duplicate it).
  `QueryCache.onError` also skips the toast specifically for a `403`
  `ApiError`, since the workout page renders a dedicated "not your
  workout" view for that case instead.
- `defaultOptions.queries.retry` skips TanStack's default retry-with-backoff
  for any 4xx `ApiError` (a client error like a 403/404 won't succeed on
  retry), while still retrying other failures up to 3 times.

**Mutations and cache updates**: rather than reflexively calling
`invalidateQueries` (which triggers a network refetch) after every
mutation, most mutations write the response directly into the cache with
`queryClient.setQueryData` when the response already contains the full
updated object - e.g. creating an exercise appends it to the `["exercises"]`
cache, saving a workout writes the updated `Workout` into
`["workout", workoutId]`. `invalidateQueries`/`removeQueries` are used
instead when a query's data is now wrong or gone rather than "fixed
in-place" - e.g. deleting a workout removes its own `["workout", id]`
cache entry (deferred until after navigating away, since removing it while
a component is still actively observing that key triggers an immediate
refetch of a now-404ing resource) and invalidates `["workouts"]` so the
history list picks up the deletion next time it's viewed.

A single workout's data can be cached under more than one query key at
once - `["workout", id]` and, while it's the in-progress workout,
`["activeWorkout"]` as well. By convention, a mutation that changes a
workout writes the result into every key that could currently be showing
it, rather than relying on just one: `updateWorkoutMutation`'s
`onSuccess` writes the saved workout into `["workout", workoutId]`,
conditionally into `["activeWorkout"]` (only if the cached active
workout's `id` matches, so it doesn't clobber a *different* workout that
happens to be active), and into the `["workouts"]` list. Follow this same
pattern for any future mutation touching workout data. Similarly, prefer
`setQueryData` over `invalidateQueries` when a navigation will unmount the
observing component immediately afterward (e.g. finishing a workout) -
`setQueryData` with an already-known value (e.g. `null` for "no active
workout" right after finishing one) applies synchronously, whereas
`invalidateQueries`'s background refetch can get cut short by the
unmount, leaving stale cached data.

**Local draft state still exists alongside the cache** where a page needs
to let the user make in-progress edits before saving - see
`WorkoutContext` below. The pattern is: seed local state from the query's
`data` once it arrives (via a `useEffect`, since this is populating
independently-mutable local state from an external source, not deriving a
value), then keep local edits in that state until a save mutation
succeeds, at which point both the local state and the query cache are
updated together so they never disagree. On the workout editor, this save
isn't a single explicit action - it's driven by autosave; see
[Autosave](#autosave-workout-editor) below.

## Authentication (`AuthProvider`)

`components/auth/AuthProvider.tsx` wraps the whole app (in `_app.tsx`,
inside the theme provider) and exposes `useAuth()`:

- Fetches the current user via `useQuery(["currentUser"], fetchCurrentUser)`
  (`GET /api/users/me`, in `lib/api/users.ts` - mirroring the backend's
  own `AuthController`/`UserController` split). Since the auth cookie is
  `HttpOnly`, the frontend can't read it directly — asking the backend
  "who am I?" is how it learns whether the visitor is signed in.
- On every route change, a `useEffect` calls the query's own `refetch()`
  (re-verifying auth, e.g. after the cookie expired) and redirects to
  `/login` if it comes back with no user and the route is one of the
  `protectedPages` (currently `/history`, `/workout/[workoutId]`, and
  `/account`). This
  is one of the few `useEffect`s that's still appropriate under TanStack
  Query: it's an imperative side effect (navigation) triggered by a route
  change, not a data-fetching concern that Query would otherwise replace.
- `refreshUser(updatedUser?)` takes an *optional* `User | null`. Login/
  register already return the fresh `User` in their response, so passing
  it writes straight into the `["currentUser"]` cache via
  `queryClient.setQueryData` - avoiding a redundant `GET /api/users/me`
  round trip. `ProfileForm`'s `updateUserInfo` mutation does the same with
  its response. Called with no arguments, it falls back to
  `invalidateQueries` so the next read refetches from the server (used
  when there's no already-known `User` object on hand).
- `logout()` calls the backend logout endpoint (which revokes the token
  server-side), clears the `["currentUser"]` cache to `null`, and
  redirects to `/login`. `PasswordChangeForm` calls this itself right
  after a successful password change, since that change already
  invalidates the current JWT server-side (see
  [backend-architecture.md](backend-architecture.md#authentication)) -
  logging out client-side just makes the UI match reality immediately
  instead of waiting for the next request to fail.

Route protection is handled client-side inside `AuthProvider` rather than
with a `middleware.ts` route guard. The query's own `isLoading` flag lets
consumers (e.g. `NavBar`) avoid flashing the wrong content (like a "Login"
link) while the initial `/api/users/me` check is still in flight.

## Rendering model

Pages are client-rendered: each page fetches its own data (workouts,
exercises, current user) via TanStack Query's `useQuery`, showing a HeroUI
`<Spinner>` while the query's `isLoading` is `true`. This keeps the
data-fetching pattern consistent across every page. Since every
data-bearing page requires authentication anyway, server-rendering that
data ahead of time wouldn't gain much — a straightforward future
enhancement would be adopting `getServerSideProps` (or the App Router) for
pages that would benefit from a faster first paint.

`pages/workout/[workoutId].tsx` additionally waits on the settings query
(`isSettingsLoading` from `useSettings()`) before rendering, rather than
just the workout/exercise queries - so a brand-new exercise's
weight/distance-unit/effort-type defaults are never seeded from the
hardcoded fallback values because the user's real settings hadn't arrived
yet (see [Account & settings](#account--settings) below).

The one recurring exception is theme-dependent UI (`index.tsx`): since
`next-themes` can't know the real theme during server rendering, these
components track a local `mounted` flag and only render theme-specific
output after the client mounts, avoiding a hydration mismatch. Dark mode
itself is no longer toggled from a standalone `DarkModeSwitch` in the
`NavBar` - it's controlled by the `theme` field in the user's settings
(`PreferencesForm`), synced into `next-themes` by `SettingsProvider` (see
below).

## State management

State is handled with plain React primitives (`useState` + Context) for
anything that isn't server data, alongside TanStack Query for everything
that is, at three scopes:

- **App-wide:** the current user lives in TanStack Query's cache
  (`["currentUser"]`), exposed app-wide via `AuthContext`/`AuthProvider`.
  Alongside it, `components/user/SettingsProvider.tsx` fetches the current
  user's settings (`["userSettings", userId]`, `GET /api/users/me/settings`)
  and exposes them app-wide via `useSettings()`; a `useEffect` calls
  `next-themes`' `setTheme(settings.theme)` whenever the settings data
  loads or changes, which is how a signed-in user's saved theme preference
  becomes the actually-applied theme on every device/session, replacing
  what used to be a per-browser `DarkModeSwitch` toggle with no
  persistence. `SettingsProvider` also fetches every per-exercise override
  (`["userExerciseSettings", userId]`, `GET /api/users/me/settings/exercises`)
  and exposes `allExerciseSettings`, `resolveExerciseDefaults(exerciseId,
  exerciseType)`, and `saveExerciseSettings` alongside the global
  settings - see [Exercise preferences](#exercise-preferences) below. See
  [Account & settings](#account--settings) below.
- **Page-wide:** `WorkoutContext` in `pages/workout/[workoutId].tsx` - the
  workout being edited is `useState` at the page level (seeded from the
  `["workout", workoutId]` query once it loads) and shared with every
  nested exercise/set component via context, since the whole workout tree
  is saved as one unit (see [backend-architecture.md](backend-architecture.md)
  on whole-tree `PUT` updates). This local draft is necessary because the
  workout is mutated in-place by the user (adding exercises/sets) before
  being saved - it can't just be the query's `data` directly, since a
  background refetch should never silently clobber in-progress edits. It's
  also the state autosave watches for changes - see
  [Autosave](#autosave-workout-editor) below.
- **Per-exercise:** `WorkoutExerciseContext` (`WorkoutExerciseProvider.tsx`),
  rendered by `ExerciseCard` around its own subtree. Exposes `showTargets`,
  `effortType`, and the derived `targets` array (see
  [Set targets](#set-targets) below) to `SetsTableRow`/`TargetsDrawer`
  without threading them through as props on every set row. The state
  itself still lives in `ExerciseCard` (`useState`/`useMemo`) since it's
  also read/written directly by that component's own JSX (the effort type
  radio group, the show-targets switch) - the provider is just a thin
  pass-through, not a second source of truth.
- **Local:** component-level `useState` for form inputs, plus the shared
  `hooks/useFormErrors.ts` hook (a single `errors` object keyed by field
  name, with `clearFieldError`/`clearErrors` helpers) for per-field
  validation errors - used by `LoginForm`, `SignupForm`,
  `ForgotPasswordModal`, `PasswordChangeForm`, and `reset-password.tsx`.

## Autosave (workout editor)

The workout editor (`pages/workout/[workoutId].tsx`) autosaves the
in-progress workout rather than requiring an explicit "Save" action -
every edit (adding/removing an exercise or set, editing notes, weight,
reps/distance/duration, effort rating (RPE/RIR), workout details) is persisted to the backend
automatically after a short debounce. Finishing a workout just sets
`finishedAt`; it doesn't need its own separate "save everything" step,
since autosave already keeps the backend caught up.

**Resuming an in-progress workout:** a workout's `finishedAt` is `null`
while it's in progress. Navigating to `/workout/new-workout` fetches
`GET /api/workouts/active` (`["activeWorkout"]`) and, if one exists,
replaces the URL with that workout's real id instead of starting a new
one - so leaving and returning to the editor resumes where the user left
off rather than prompting to start a new workout. The backend also
rejects creating a second workout while one is already active (see
[backend-architecture.md](backend-architecture.md)).

**Tracking "dirty" state without extra re-renders:** rather than marking
specific edit call sites as dirty (which would require touching every
child component that edits the workout), `WorkoutContext`'s `setWorkout`
itself is wrapped at the page level: every call sets `isDirtyRef.current
= true` and mirrors the new value into `workoutRef.current`, then
delegates to the real `useState` setter. Child components are unaffected -
they already call `setWorkout` from context. Two `useRef`s do the
otherwise-tricky parts here:
- `isDirtyRef` distinguishes a real user edit from `setWorkout` calls that
  aren't - e.g. syncing state after the load query resolves, or after a
  save mutation's `onSuccess` - which must *not* re-trigger another
  autosave.
- `workoutRef` holds the latest workout *synchronously*, because
  `setState` schedules a re-render asynchronously. Code that needs "the
  current workout right now" (flushing before navigation, for example)
  reads `workoutRef.current` rather than the `workout` state variable,
  which could still be one render behind.

**The debounce** is a `useEffect` watching `[workout]`: if the change was
a real edit (`isDirtyRef.current`), it resets the flag and schedules a
`setTimeout` (`AUTOSAVE_DELAY_MS`, currently 300ms) that calls
`saveWorkout(workoutRef.current)`; the timer id lives in `saveTimeoutRef`
so it can be reached and cancelled outside the effect. `saveWorkout` picks
`addWorkoutMutation` or `updateWorkoutMutation` based on whether the
workout has been persisted yet, and both are called via `.mutateAsync`
(not `.mutate`) so callers that need to `await` completion (finishing,
flushing) can, while fire-and-forget call sites still attach a no-op
`.catch(() => {})` purely to silence unhandled-rejection console noise -
the global `MutationCache.onError` handler (see above) shows the actual
error toast regardless.

**Flushing before navigation:** the debounce alone isn't enough - without
it, navigating away (or clicking "Finish") while an edit is still sitting
in the debounce timer would lose that edit. `flushPendingSave` clears any
pending timer and, if there's unsaved work, awaits `saveWorkout`
immediately. A subtlety: the debounce effect clears `isDirtyRef.current`
the moment it *schedules* a timer, not when the timer *fires* - so
`flushPendingSave` must also treat "a pending timer currently exists"
(captured as `hasPendingTimer` before clearing it) as a reason to flush,
not just `isDirtyRef.current` alone. This is wired up to two triggers:
- `router.events.on("routeChangeStart", ...)` flushes on any client-side
  navigation. It also force-blurs `document.activeElement` first, since
  the Notes/Weight/Reps (or Distance/Duration)/Effort Rating inputs only commit their value to
  `WorkoutContext` on blur (not on every keystroke) - without this, a
  value typed but never blurred (e.g. the user clicks a nav link while
  still focused in the field) wouldn't be in `workout` yet for
  `flushPendingSave` to save. In practice this is a no-op for ordinary
  clicks (clicking elsewhere already fires blur before the click handler
  runs) and doesn't cover browser back/forward or tab close, which would
  need a `beforeunload` + `navigator.sendBeacon` approach instead - not
  currently implemented.
  Since this effect's dependency (`router.events`) is a stable reference,
  the effect (and the closure it captures) only runs once - so the handler
  reads the latest `flushPendingSave` through a ref
  (`flushPendingSaveRef.current = flushPendingSave`, reassigned every
  render) rather than calling it directly, to avoid acting on a stale
  closure.
- `completeWorkout` (the "Finish Workout" button) awaits
  `flushPendingSave()` before calling `finishWorkoutMutation`, so the
  workout is guaranteed to reflect the latest edits before `finishedAt` is
  set.

**Saving indicator:** a brief "Saving..." label (`showSaving` state) is
shown for a fixed, minimum duration whenever a save is triggered -
intentionally decoupled from the mutation's actual `isPending` state,
since a fast local save could resolve before a human would ever perceive
an `isPending`-driven indicator. `showSavingIndicator()` sets `showSaving`
to `true` and (re)starts a fixed-length `setTimeout` to hide it again;
it's called from the debounce effect (right when a real edit is detected,
not from inside `saveWorkout`), so it appears immediately rather than only
after the debounce delay and network round trip.

## Set targets

Each set can optionally have target ranges for whichever fields its
exercise type actually uses: reps (`targetRepsMin`/`Max`, `Reps`
exercises), distance (`targetDistanceMin`/`Max`, `Distance`/`Cardio`),
duration (`targetSecondsMin`/`Max`, `Time`/`Cardio`), and always effort
(`targetEffortMin`/`Max`, RPE or RIR depending on the exercise). Targets
are edited in bulk via `TargetsDrawer`, opened from `ExerciseCard`'s
options menu, rather than per-set inputs in the sets table - a common use
case is applying the same target to several sets at once (e.g. three
backoff sets all targeting 8-10 reps).

**Grouping sets into target rows:** `ExerciseCard`'s `deriveTargets(sets)`
groups the exercise's sets by identical target values into a `SetTargets[]`
(`{ setIndices, targetRepsMin, targetRepsMax, targetDistanceMin,
targetDistanceMax, targetSecondsMin, targetSecondsMax, targetEffortMin,
targetEffortMax }`, defined in `types/workout.ts`) - sets with no target
values at all are omitted. This is recomputed fresh from `sets` on every
render (`useMemo`) rather than kept as independent state, so it can never
drift out of sync with the actual per-set data (e.g. after a set is added
or removed). `TargetsDrawer` seeds its own local per-row draft/selection
state from this array whenever it opens, and writes changes back onto the
individual sets in `WorkoutContext` - `targets` itself is read-only from
the drawer's perspective.

**"Apply to all sets":** a target row can be marked as applying to every
set, including ones added later - this is the common case for a single
fixed target across an entire exercise. Since this intent ("I want this
target on every set, even future ones") can't be inferred purely from
which sets currently share a target, it's tracked explicitly on
`WorkoutExercise.targetAppliesToAllSets` rather than derived. That field
is frontend-only and isn't persisted to the backend, so a freshly loaded
workout won't have it set - `deriveAppliesToAllSets` falls back to
inferring it (a single target row currently covering every set) in that
case. Only one target row may claim "apply to all" at a time, since it's
mutually exclusive with any other row having its own sets claimed.

**`TargetsDrawer`'s per-exercise-type inputs:** which target-range inputs
a drawer row shows (and how they're laid out) depends on
`WorkoutExercise.exerciseType`, mirroring the same per-type field split
used in the sets table itself (see below): `Reps` shows min/max reps and
min/max effort (a 5-column grid on desktop, one full-width row per pair on
mobile); `Time` additionally swaps reps for a min/max duration pair (an mm:ss
label sitting above its own minutes/seconds input pair, since a floating
label can't sensibly describe two stacked inputs at once); `Distance`
swaps reps for min/max distance; and `Cardio` needs three pairs at once
(distance, duration, effort) rather than two, so it gets its own wider
grid (an 8-column grid on desktop fitting distance+duration on one row and
effort+the apply-to-all/apply-to-sets controls split half-and-half on a
second row; one full-width row per control on mobile, same as the other
three types). The distance inputs' end content (the unit label, e.g.
"m"/"km"/"mi") can visually collide with the floating label when the
input is empty and the label hasn't moved outside yet - HeroUI 2.7.8
doesn't expose a `labelPlacement="outside-top"` option (that's a v2.8+
API), so this is currently accepted as a minor, value-dependent visual
quirk rather than solved outright.

**Displaying targets in the sets table (`SetsTable`/`SetsTableRow`):**
targets are *not* shown as extra text next to each input - that approach
was tried and discarded because long ranges (e.g. a duration range like
"1:30-2:45") would either wrap the row's layout or get clipped depending
on how it was positioned, and this app is used primarily on mobile where
vertical/horizontal space is especially tight. Instead, each of
`SetsTable`'s three column headers (Weight/Distance, Reps/Distance/Duration,
Effort) gets a small `TargetIcon` button next to its label whenever *any*
set in the exercise has a target for that column's field(s); pressing it
opens a `Tooltip` listing the target for every set, grouped and labelled
by set range (e.g. a single top set plus three backoffs targeting 5-8 reps
renders as "Set 1: 1" / "Sets 2-4: 5-8"). This keeps the table itself
exactly as wide as the actual input values, at the cost of the target no
longer being visible inline without opening the tooltip. Values are still
colour-coded against their own set's target without needing the tooltip
open (see below) - the tooltip exists to answer "what *is* the target?",
not "is this value within it?".

**Colour-coding actual vs. target values** (`SetsTableRow`): reps,
distance, and duration all share one helper,
`getTargetRangeTextColor(value, min, max)` - the value is shown in red
when it falls below a set minimum (unambiguous regardless of training
goal), in green when it exceeds a set maximum but *only* when both a min
and max are set (a deliberate range - an exceeded max with no min set is
left uncoloured, since that's genuinely ambiguous, e.g. bonus reps vs. a
soft ceiling the lifter meant to enforce), and left uncoloured otherwise.
Effort rating has its own `getEffortTextColor`, kept separate rather than
folded into the shared helper: it colours any out-of-range value (in
either direction) amber/warning rather than red or green, since whether
higher or lower effort is "better" depends on the lifter's goal (e.g. a
bodybuilder training close to failure vs. a powerlifter leaving more in
the tank) - unlike reps/distance/duration, there's no universally "good"
direction to color-code.


## Account & settings

`pages/account.tsx` is a single protected page with a HeroUI `<Tabs>` of
three panels, each backed by its own component in `components/user/`:

- **Profile** (`ProfileForm.tsx`) - edits `email`/`firstName`/`lastName`/
  `displayName` via `PATCH /api/users/me`, sending only the fields that
  changed (diffed against the current `User`) as a `PatchUser`. Changing
  the email specifically routes through `ConfirmationModal` first (see
  below), since it has side effects (re-verification, a confirmation
  email to the *old* address) worth calling out before submitting. On
  success, `refreshUser(updatedUser)` writes the result straight into the
  `["currentUser"]` cache.
- **Preferences** (`PreferencesForm.tsx`) - edits the current user's
  `UserSettings` (theme/weight unit/distance unit/effort type/show-1RM)
  via `PATCH /api/users/me/settings`, using the same dirty-field-diffing
  pattern as `ProfileForm` to send a minimal `Partial<UserSettings>`
  patch. On success, writes the result directly into the
  `["userSettings", userId]` cache (see [State management](#state-management)
  above) rather than invalidating, so the new theme/units apply
  immediately without an extra round trip.
- **Security** (`PasswordChangeForm.tsx`) - changes the current password
  via `POST /api/auth/change-password`. Confirming the change opens a
  `ConfirmationModal` warning that the user will be logged out; on
  success, calls `logout()` immediately (see
  [Authentication](#authentication-authprovider) above).

`components/user/SettingsProvider.tsx` is covered in
[State management](#state-management) above - it's what makes the
Preferences tab's `theme` field actually change the app's rendered theme,
and what seeds the workout editor's defaults below.

### Exercise preferences

A fourth, full-width section below the three-tab `<Tabs>` lets a user
override their global settings for individual exercises (e.g. always log
"Deadlift" in `kg` even though their global default is `lbs`).

- **`ExercisePreferencesList.tsx`** renders the user's overrides
  (`allExerciseSettings` from `useSettings()`) as a paginated HeroUI
  `<Table>` on desktop and a stacked list of `Card`s on narrower
  viewports, switching on a `(max-width: 767px)` media query
  (`useMediaQuery` from `react-responsive`) - HeroUI's `<Table>` has no
  built-in orientation option, and a horizontal-scrolling table was judged
  a worse mobile experience than duplicating the row markup into a card
  layout. Both layouts share the same filter (`filterItemsByName`, by
  exercise name), `rowsPerPage` (5 on mobile, 10 on desktop), and `page`
  state, with `pages` derived from the *filtered* list (not the full
  `allExerciseSettings`) so the page count tracks what's actually
  displayed; `page` is clamped back into range during render if resizing
  between the two `rowsPerPage` values would otherwise leave it pointing
  past the new last page.
- **`ExercisePreferencesModalForm.tsx`** is the add/edit form, opened in a
  HeroUI `<Modal>` from a button on the list. Exercise selection is a
  HeroUI `<Autocomplete>` backed by the shared `useExercises()` hook
  (rather than reusing `SelectExerciseDrawer`, which is purpose-built for
  the workout editor's exercise-adding flow) filtered with the same
  `filterItemsByName` utility used by `SelectExerciseDrawer` itself (see
  below). Once an exercise is selected, the form renders only the
  setting fields valid for that exercise's type (e.g. no distance unit
  for a `Reps` exercise), each as a radio group defaulting to the
  resolved value (override, or the user's global default if no override
  exists). A warning `Alert` explains that saving all fields back to
  their defaults deletes the override rather than storing a no-op row
  (see [database-design.md](database-design.md#exercise_settings)); the
  Save button is disabled whenever the form is unchanged from its initial
  state (`isDirty`) or, in add mode, matches every default already
  (`isAllDefault`) - a client-side mirror of the same check the backend
  enforces, so the user gets instant feedback instead of a round-trip
  `400`.
- **`filterItemsByName.ts`** (`frontend/utils/`) is a generic
  `filterItemsByName<T>({ items: T[], filterValue: string, getName: (item:
  T) => string })` utility extracted from what was originally
  `filterExercisesByName`
  (`SelectExerciseDrawer`'s own inline filter) once a near-identical
  filter was needed in `ExercisePreferencesModalForm` too. It's generic
  over `getName` rather than a growing union of accepted item types,
  since the original `Exercise[] | ExerciseSettings[]` approach wouldn't
  have scaled to future call sites that filter by name on some other
  shape entirely. It splits both the filter value and each item's name
  into whitespace-separated parts and matches when every filter-value
  part is a substring of *some* name part, independent of order - so
  "inc bench" matches "Bench Press (Incline)".
- **`hooks/useExercises.ts`** centralizes the `["exercises"]` query
  (`exercisesQueryKey` + the `useQuery` call) that both
  `SelectExerciseDrawer` and `ExercisePreferencesModalForm` need, so they
  share one cache entry instead of each component issuing its own
  `useQuery` for the same data.
- `saveExerciseSettings` (from `useSettings()`) is also what powers the
  workout editor's "Save as default for this exercise" button - see
  [Workout editor settings defaults](#workout-editor-settings-defaults)
  below.

### Workout editor settings defaults

`useSettings()` is also consumed outside the Account page: in
`pages/workout/[workoutId].tsx`'s `addExercise` and
`components/workout/ExerciseCard.tsx`'s `changeExercise`, the new/changed
exercise's `weightUnit`/`distanceUnit`/`effortType`/`showOneRepMax`
default from `resolveExerciseDefaults(exerciseId, exerciseType)` rather
than the raw global settings directly - this resolves, per field, a
three-level precedence of per-exercise override → global `UserSettings` →
a hardcoded fallback (`lbs`/`meters`/`rpe`/`true`-for-`Reps`) in case
settings haven't loaded yet (which the `isSettingsLoading` guard on the
page's spinner condition is meant to make unreachable in practice).
`effortType` is handled differently on `changeExercise`: it's deliberately
*not* re-resolved when only the exercise type changes on an already-added
exercise, since the user may have intentionally picked a different effort
type for that specific exercise and switching exercise type shouldn't
silently discard that choice - only a brand-new exercise (`addExercise`)
seeds `effortType` from the resolved defaults. `ExerciseCard` also exposes
a "Save as default for this exercise" button that calls
`saveExerciseSettings` directly with the exercise's current in-editor
values, letting a user create/update an override without leaving the
workout they're logging - the same `PUT` endpoint and normalization
behavior used by the Account page's Exercise Preferences form (see
[Exercise preferences](#exercise-preferences) above).

## Types & factories

`types/` mirrors the backend's DTOs, split by feature area to match the
backend's own `DTOs/` folder split (see
[backend-architecture.md](backend-architecture.md#layering-controller--service--dbcontext)):
`types/auth.ts` (`RegisterData`, `LoginData`, `ResetPasswordData`,
`ChangePasswordData`, `AuthResponse`), `types/user.ts` (`User`,
`UserSettings`, `PatchUser`), `types/common.ts` (the shared enums used
across both users and workouts - `WeightUnit`, `DistanceUnit`,
`EffortRatingType`, `ExerciseType`, `Theme`), and the workout-specific
types (`Workout`, `WorkoutExercise`, `Set`, `Exercise`) in their own file.
This gives the frontend compile-time safety against the shapes the API
actually returns.
`lib/factories/` provides `createEmptyWorkout()` /
`createEmptyWorkoutExercise()` / `createEmptySet()` used when starting a
new workout or adding a new exercise/set — centralizing default values
(e.g. today's date, `weightUnit: "lbs"`) in one place instead of
duplicating object literals across components.

## Validation

Form validation rules are implemented independently on both sides: the
backend DTOs enforce the source-of-truth rules
(`Validation/WeightRangeAttribute.cs` etc., see
[backend-architecture.md](backend-architecture.md)), and the frontend
mirrors the same rules for a responsive UX — e.g.
`SetsTableRow.handleWeightChange` uses a regex plus a numeric check to
block keystrokes that would produce an invalid weight (not 0–9999, not in
steps of 0.5) before the value is even committed to state, and
`lib/validation/userValidation.ts` mirrors the backend's required-field/
length/format rules for the auth and account forms (see below).
`TargetsDrawer` reuses the same reps/distance/duration/effort regexes used
for each exercise type's set inputs for the matching target fields, plus a
min-must-not-exceed-max check on blur (clamping the max down to the min
rather than rejecting the edit) mirroring the backend's
`WorkoutExerciseDto.Validate` rule — this now covers all four target
pairs (reps, distance, duration, effort), not just reps/effort. The
comments in the frontend
validation code explicitly reference which backend rule they're
mirroring, which is a handy pattern if this ever grows into a shared
validation schema (e.g. Zod) down the line.

`lib/validation/userValidation.ts` follows the same mirrored-rules
pattern for the Account page's forms: a set of small pure validators
(email format, name/display-name length, password length/match) plus a
generic `runValidators(values, validators)` helper that validates each
field and returns only the failing ones, shared by `ProfileForm`,
`PasswordChangeForm`, `LoginForm`, `SignupForm`, `ForgotPasswordModal`,
and `reset-password.tsx`.

## UI/styling conventions

- **HeroUI components** are used directly wherever possible
  (`Button`, `Input`, `Form`, `Modal`, `Navbar`, `Table`, `Tabs`,
  `useDisclosure` for modal open/close state, `addToast` for
  notifications) rather than building custom equivalents.
- **Tailwind utility classes** handle layout/spacing directly in JSX,
  keeping styling co-located with markup. `styles/globals.css` is
  minimal: just the three `@tailwind` directives plus a couple of global
  overrides (hiding number input spin buttons).
- **Dark mode** uses `next-themes`'s `class` strategy
  (`attribute="class"` in `_app.tsx`, `darkMode: "class"` in
  `tailwind.config.ts`), defaulting to dark (`defaultTheme="dark"`).
  Theme-specific images (e.g. the landing page screenshots) ship as
  separate light/dark `.webp` assets swapped based on `resolvedTheme`,
  rather than using CSS filters.
- **Icons** come from two sources: `@iconify/react`'s `<Icon icon="..." />`
  for most icons (loaded by name from Iconify's icon sets), and a handful
  of hand-written SVG components in `icons/` for icons used adjacent to
  HeroUI form controls (e.g. `DeleteIcon`, `EditIcon`, and `TargetIcon`,
  used in `SetsTable`'s column headers to indicate a column has a target
  set — see [Set targets](#set-targets)).
- **Scrollable `Drawer`/`Modal` bodies with a dynamic list of items:** wrap
  each repeated block in a real element (e.g. `<div>`), never a
  `<Fragment>`. A `Fragment`-wrapped group renders its children as direct
  flex items of the scrollable container; if any of those children uses a
  HeroUI component with `overflow-hidden` baked into its theme classes
  (e.g. `Button`), its CSS flexbox "automatic minimum size" becomes `0`
  instead of its content size, so once the list overflows, flex-shrink can
  collapse that child to `0` height entirely rather than letting the
  container scroll (discovered in `TargetsDrawer`, where "Remove Target"
  buttons silently disappeared past the third target on mobile). Wrapping
  each block in its own `<div>` makes that div the flex item instead, so
  its own min-content size protects the whole group from being shrunk.
- **HeroUI `Tooltip` doesn't offer a "toggle on click" mode:** by default,
  pressing the trigger while the tooltip is already open re-opens it
  instantly rather than closing it, because HeroUI's internal
  pointerdown-outside handler closes the tooltip *before* the press event
  that reopens it is processed, so a naive `onPress={() => setIsOpen(!isOpen)}`
  always observes the stale "still open" state. `SetsTable`'s
  `renderTargetIndicator` works around this by driving `isOpen` manually
  (controlled `Tooltip`, no built-in trigger toggling) and toggling it
  from the trigger `Button`'s `onPointerDown` instead of `onPress` — that
  fires before HeroUI's own close-on-outside-pointerdown handler, so the
  toggle sees the up-to-date `isOpen` value. `onPress` is still used, but
  only as a keyboard/screen-reader fallback (guarded to fire solely for
  `pointerType === "keyboard" | "virtual"`), since synthetic activations
  don't go through `onPointerDown`.

## Dependency notes

- `@supabase/supabase-js` is listed as a dependency in `package.json` but
  isn't imported anywhere in the codebase — it's a leftover from an
  earlier iteration of the project and can be removed next time you're
  touching dependencies.

## Dependency version strategy

- **HeroUI stays on v2 indefinitely.** HeroUI v3 is a substantial rewrite
  (component APIs and styling approach changed significantly enough that
  migrating would mean effectively re-implementing most of the UI layer).
  Given the size of that effort relative to the benefit, this project is
  expected to remain on HeroUI v2 for the foreseeable future. Always
  consult the **v2** HeroUI documentation, not the current default (v3)
  docs.
- **Tailwind v3 → v4 is a plausible future upgrade**, but it's gated on
  HeroUI: HeroUI's own Tailwind v4 support starts at **HeroUI v2.8.0**
  (this project is currently on v2.7.8), so upgrading Tailwind first would
  break HeroUI's styling. The realistic path is: upgrade HeroUI to
  `>=2.8.0` (still v2, so no rewrite required) first, then upgrade
  Tailwind to v4 and migrate `tailwind.config.ts` to v4's CSS-based config.
