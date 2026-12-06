# Workout Log Web Application

This application allows a user to enter their workout data and save it to view or update at a later date. Each exercise has a toggle for rating effort in RPE (Rate of Perceived Exertion) or RIR (Reps in Reserve). It also includes a one-rep max calculator page that calculates your one-rep max based on the weight, reps, and RPE/RIR of a set you performed in the past. A table is displayed showing the estimated weight you can lift between 1-10 reps at RPE 6-10 (or the equivalent RIR 0-4) range. View the deployed website at [https://workoutlogapp.vercel.app](https://workoutlogapp.vercel.app).

If you would like to test this application without creating an account, you may use the Test User account.

Email: workoutlogtestuser@gmail.com
<br>
Password: testuserpassword

Please be respectful and do not save anything inappropriate in the notes sections on this account.

## Getting Started

This project is split into two parts: a .NET Web API backend ([`/backend`](/backend)) and a Next.js frontend ([`/frontend`](/frontend)). You'll need a local Postgres database, the backend running, and the frontend running:

```bash
# 1. Database - starts a local Postgres 16 container
cd backend && docker compose up -d

# 2. Backend - requires the .NET 10 SDK
cd WorkoutLogAPI/WorkoutLogAPI
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=workout_log_dev;Username=postgres;******"
dotnet user-secrets set "Jwt:SecretKey" "any-random-string-at-least-32-characters-long"
dotnet run   # listens on http://localhost:5258

# 3. Frontend - in a separate terminal, from /frontend
npm install
cp .env.local.example .env.local
npm run dev   # open http://localhost:3000
```

**See [`docs/development-guide.md`](docs/development-guide.md) for the full walkthrough** &mdash; email/password-reset (Brevo) setup, the `appsettings.json` configuration reference, and testing the API directly via the included `.http` file.

## Documentation

More in-depth write-ups live in [`docs/`](docs):

| Document | Covers |
| --- | --- |
| [`development-guide.md`](docs/development-guide.md) | Full local setup instructions. |
| [`database-design.md`](docs/database-design.md) | Postgres schema, entity-relationship diagram, and design rationale. |
| [`backend-architecture.md`](docs/backend-architecture.md) | ASP.NET Core project structure, request pipeline, and authentication design. |
| [`api-reference.md`](docs/api-reference.md) | Endpoint-by-endpoint API reference. |
| [`frontend-architecture.md`](docs/frontend-architecture.md) | Next.js project structure, data flow, and UI/styling conventions. |
| [`infrastructure.md`](docs/infrastructure.md) | Hosting topology across Render, Vercel, and Neon. |
| [`ci-cd.md`](docs/ci-cd.md) | GitHub Actions pipeline: tests, staging/production deploys, E2E tests. |
| [`playwright-tests/README.md`](playwright-tests/README.md) | Running and writing end-to-end tests. |

## Pages

### Workout Page

![Image of workout page](/frontend/public/img/workout_dark.webp)

When a new workout is started, the title is defaulted to \[Today's Date YYYY-MM-dd\] Workout, the date is defaulted to today, and there is an optional section for overal workout notes.

The 'Add Exercise' button opens a modal that shows a list of pre-loaded exercises, grouped by exercise type (**Weight/Reps**, **Weight/Time**, **Weight/Distance**, **Distance/Time** i.e. cardio) in a collapsible accordion, and has tabs for user-created exercises and new exercise creation (which also requires picking one of those four types, fixed for the life of the exercise). Once an exercise is selected or a new exercise is created, it can be added to the workout.

The exercise card has an options button that allows you to change the weight unit from lbs to kg (hidden for Distance/Time exercises, which have no weight), change the distance unit between meters/kilometers/miles (only shown for exercises with a distance field), change the effort rating type from RPE to RIR (RIR is only available for Weight/Reps exercises), toggle a switch to show or hide the estimated one-rep max (Weight/Reps only), and toggle a switch to show or hide set targets. An actions button beside the exercise title allows you to change the exercise (to a different exercise, optionally of a different type — doing so resets each set's type-specific fields), view your history of performing that exercise, set targets (see below), or delete the exercise.

The exercise card includes a notes section (for the exercise as used in this workout). Which inputs appear in the sets grid depends on the exercise's type: **Weight/Reps** shows weight, reps, and effort rating; **Weight/Time** swaps reps for a duration (minutes:seconds) input; **Weight/Distance** swaps reps for a distance input; and **Distance/Time** (cardio) shows distance, duration, and effort rating, with no weight at all. All of these inputs have rules enforced by regex patterns, and on mobile devices, the numeric keyboard with a decimal is opened \(**Weight:** 0-9999, only 0 or 5 after the decimal. **Reps:** 0-9999, whole numbers. **Distance:** 0-9999, only 1 digit after the decimal. **Duration:** 0-9999 minutes and 0-59 seconds, whole numbers. **RPE:** 0-10, 0 or 5 after the decimal. **RIR:** 0-10, whole numbers.\). Each set has a delete button, and sets can be added with the 'Add set' button. If there are any sets present between 1-10 reps at RPE 6-10 (or the equivalent RIR 0-4), the estimated one-rep max will be calculated based on your best set is and displayed below the sets grid.

A 'Set targets' action on the exercise card's actions menu opens a drawer for setting optional target ranges for whichever fields the exercise's type uses (reps, distance, duration, and/or effort), applied to one or more sets at once via an 'Apply to Sets' multi-select (or an 'Apply to all' checkbox, which also carries the target over to any sets added later). Once a target is set, a small target icon appears next to the relevant column header(s) in the sets grid; tapping it opens a tooltip listing the target for every set (grouped by range, e.g. "Set 1: 1" / "Sets 2-4: 5-8"), rather than showing the range inline next to every input. The actual reps/distance/duration values in the sets grid are colour-coded against their own set's target: a value below the target minimum is shown in red, and above the target maximum in green (when both a minimum and maximum are set); effort rating outside its target range, in either direction, is shown in amber, since whether higher or lower effort is desirable depends on your training goal.

While a workout is in progress, it is autosaved shortly after each change, so there is no manual save step and no risk of losing progress if you navigate away or close the tab. Pressing the 'Finish Workout' button marks the workout as finished and takes you to the history page.

Once a workout is finished, autosave is turned off to protect its data from accidental edits. Any further changes must be saved manually by pressing the 'Finish Editing' button, which shows a confirmation modal before saving (if no changes were made, it simply returns to the history page). Existing workouts also have a delete button that removes the workout from the workout history view (hard-deleted if it was never finished, soft-deleted if it was finished).

### History Page

![Image of history page](/frontend/public/img/history_dark.webp)

The history page displays all of the logged in user's saved workouts in a card including the title, date, notes, and a list of exercises performed. The 'View/Edit' link will open the workout on the workout page.

The workouts can be filtered by date range, and grouped by month or week.

### Calculator Page

![Image of calculator page](/frontend/public/img/calculator_dark.webp)

The calculator page allows you to enter the weight, reps, and effort rating values for a set you have performed, and it will calculate your estimated one-rep max, along with a table of estimated weights you can lift between 1-10 reps at RPE 6-10 (or the equivalent RIR 0-4). A toggle lets you switch the effort rating input between RPE and RIR, converting any value already entered and updating the table accordingly. The input rules are slightly different on this page. Reps must be between 1-10, RPE must be between 6-10, and RIR must be between 0-4. If you are interested in how this calculation is done and are curious about RPE, you can read [this article](https://fiftyonestrong.com/rpe/).

### Login/Sign up Page

![Image of login page](/frontend/public/img/login.webp)

Users have the option to login or sign up with an email address and password. The sign up page requires an email address, password, first/last name, and an optional display name. Authentication is handled by the .NET backend using bcrypt-hashed passwords and JWTs. If there is no logged in user, navigating to the workout or history pages will redirect the user to this page. The home page and calculator pages do not require authentication because they do not display or save any user data.

**Note:** Image is outdated. Login with Magic Link is no longer available.

### Account Page

The account page (linked from the avatar menu in the navbar) has three tabs:

-   **Profile** — update your email, first/last name, and display name. Changing your email shows a confirmation warning first (since an incorrect address would prevent you from receiving future notifications), re-requires email verification, and sends a confirmation email to your *previous* address so an unexpected email change is never silent.
-   **Preferences** — set your default theme (light/dark), weight unit (lbs/kg), distance unit (meters/kilometers/miles), effort rating type (RPE/RIR), and whether to show the estimated one-rep max. These become the defaults applied whenever you add a new exercise to a workout, and changing your theme here applies immediately, app-wide.
-   **Security** — change your password (requires your current password). A confirmation warns you that you'll be logged out of your current session afterward, and a confirmation email is sent in case the change wasn't you.

Below the tabs, an **Exercise Preferences** list lets you override your default settings for individual exercises — e.g. always log "Deadlift" in kg even though your global default is lbs. Add or edit an override from a modal form that only shows the fields relevant to the selected exercise's type; saving an override back to every default value deletes it instead of keeping a redundant entry. The list is a sortable/searchable table on desktop and a stacked card list on mobile. You can also save an exercise's current in-workout settings as its default directly from the workout editor, without visiting the account page.

## Tech Stack

### Frontend

-   Next.js
-   Typescript
-   TanStack Query
-   HeroUI
-   Tailwind CSS

### Backend

-   .NET Web API
-   Entity Framework Core \(Npgsql provider\)
-   Postgres
-   JWT authentication with bcrypt-hashed passwords
-   OpenAPI + Scalar for interactive API documentation

## Future Improvements

-   Add a page to view and edit user-created exercises.
-   Add an analytics page with charts to monitor exercise progress over time (one-rep max, tonnage, total reps, volume, etc.)
-   Add a user dashboard showing recent workouts and options to show progress charts for selected exercises.
-   Add an option to export workouts to an Excel file.

## Known Bugs/Issues

-   The one-rep max calculation sometimes differs by 1 lbs/kg due to floating point precision. This is not a huge issue since this is an estimate, and 1 lbs/kg is almost negligible since most weights in commercial gyms are not precise.
