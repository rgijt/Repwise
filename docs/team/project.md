# Repwise: project brief

Every team agent reads this first. Keep it to about one page.

## What it is

A workout logger used on the phone **during** a workout. It answers three questions: am I getting stronger, am I missing body parts, and how many sets does each muscle get per week. Built for one user, the owner, installed as a PWA on Android and iPhone. Works fully offline; no accounts, no server.

**Users:** the owner is the main user. A few friends are trying it on their own phones, each with their own on-device data.

## Features that work today

- **Workout** (`/`): today's card from the active routine, start a workout, log sets with prefilled values, focus view, workout timer, edit or remove exercises, summary.
- **Routines and plans** (`/routine`, `/library/routines`, `/library/plans`): weekly routine with day strip and upcoming days, a rest circle beside the timer (rest time per exercise, default 2:00), expected sets per plan exercise (default 3) used in muscle counts and shown during the workout, routine overview with Exercises, Muscles and History tabs.
- **History** (`/history`): past workouts, workout detail and editing.
- **Progression** (`/progression`): three sections shown as small tabs beside the title, Workouts (same list as `/history`, with a floating "+" button to add a past workout; `?tab=history`), Exercises (every exercise with search and muscle filter) and Muscles (sets and strength per muscle group). Swipe sideways or tap to switch. One time filter (all time, this week, last week, past 4 weeks or a custom range) applies to all three and is not stored. The last section is remembered in `localStorage` (not in the backup).
- **Exercise pages** (`/exercises/{id}`): per-exercise progress chart, best sets and personal records, logging page per exercise. `/exercises` redirects to Progression.
- **Library** (`/library`): three tabs, Routines, Plans and Exercises (exercise families), each with a button to add a new one. Swipe or tap to switch; the last tab is remembered in `localStorage` (not in the backup).
- **Muscle counts**: sets per muscle in the workout summary, a routine's Muscles view and Progression; compound lifts count toward secondary muscles.
- **Exercise library** (`/library/exercises`, `/library/families`): seeded catalogue of exercise families with variations, equipment, attachments, single arm.
- **Profile** (Settings): optional picture, username, height, email and date of birth, stored on the device.
- **Backup** (Settings): export and import a JSON backup (schema version 8).

## Stack and folders

- .NET 10, Blazor WebAssembly standalone PWA, Tailwind CSS v4 (built by MSBuild via `npx @tailwindcss/cli`, needs Node and `npm ci` in `src/Repwise.Web`).
- `src/Repwise.Core`: domain (`Domain/`), storage repositories and interfaces (`Storage/`), metrics (`Metrics/`), logging helpers (`Logging/`), backup (`Backup/`). Pure C#, all logic worth testing lives here.
- `src/Repwise.Web`: pages (`Pages/`), components (`Components/`), layout and tab bar (`Layout/`), services (`Services/`), styles (`Styles/app.css`, generates the gitignored `wwwroot/css/app.css`).
- `tests/Repwise.Tests`: xUnit, bUnit for components, `FakeTimeProvider` for time.
- **Workout data** is stored on the device in **IndexedDB** through `wwwroot/js/db.js` and `Services/IndexedDbRecordStore.cs`, behind `IRecordStore`. Stores: exercises, workouts, sets, plans, routines, families, profile. All entities have a client `Guid` Id, `CreatedAt`, `UpdatedAt` and soft delete `DeletedAt` (sync-ready, never hard-delete). Older data is migrated on load (see `LegacySeed*`, `ExerciseCatalog`).
- Deployed to GitHub Pages by `.github/workflows/deploy.yml` on every push to `main`.

## Commands (run from the repository root, all tried)

- Install: `cd src/Repwise.Web && npm ci` (the build also does this when `node_modules` is missing)
- Build: `dotnet build` (expected: 0 warnings, 0 errors)
- Lint: no separate linter. `dotnet build` with 0 warnings is the check. `dotnet format` is not used: it reports existing whitespace issues and there is no `.editorconfig`.
- Test: `dotnet test` (695 tests passing on 2026-12-22)
- Run: `dotnet run --project src/Repwise.Web`, then open http://localhost:5076. Use a 390 x 844 viewport.
- Publish: `dotnet publish src/Repwise.Web -c Release -o publish`

## Visual direction

- Dark UI on Tailwind `stone` greys (e.g. `bg-stone-900`, `text-stone-400`), bottom tab bar with five tabs: Workout, History, Progression, Library, Settings.
- Accent colour **Ember** (orange): `accent-200` to `accent-500`, defined in `Styles/app.css` under `@theme`. Text on `accent-400` uses `stone-950`.
- System font stack (Tailwind default). Short slide animations (`animate-slide-*`).
- Shared components to reuse: `ItemList` (lists in plans, routines, variations, library), `ExercisePicker`, `SetLogger`, `RoutineDayStrip`, `LineChart`, `BodyFigure`, `MuscleGroupFilter`.
- Touch targets at least 44 px, one-handed use mid-workout.

## Conventions

- Logic in `Repwise.Core` with xUnit tests; UI in Razor components with bUnit tests where useful.
- Storage only through the repository interfaces; never break loading of data saved by earlier versions; bump the backup schema when the stored shape changes.
- Units are kg only.
- Commit messages: `feat:`, `fix:`, `docs:`, `test:` prefix and a short summary.
- Earlier designs and plans are in `docs/superpowers/specs` and `docs/superpowers/plans`; read the relevant one before changing a feature.

## Owner decisions (2026-12-22)

- **Users:** the owner, plus a few friends trying it. Design for one person logging their own training; nothing may break the data friends already have on their phones.
- **Goal right now:** an automated development cycle with this agent team. Product direction comes from the owner's issues, not from the team.
- **Approval:** nothing is implemented without the owner's approval of the spec. Anything outside the approved spec (new dependency, stored data or backup schema change, navigation change) goes back to the owner as an open question.
- **Design direction:** Ember, as in the code today. Do not change the direction.
