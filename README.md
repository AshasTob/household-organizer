# 🏠 Household Organizer

A tiny, mobile-first home app for a small household — built so a couple of
people can track expenses and plan events together without paying anyone
a SaaS subscription.

![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Blazor](https://img.shields.io/badge/Blazor-Server-512BD4?logo=blazor&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-blue)
![Cost](https://img.shields.io/badge/hosting-≈%20%240%2Fmonth-brightgreen)

---

## ✨ Features

### 💸 Expense tracking
- **3-tap entry**: huge numeric keypad → category chip → Add. Designed for one
  thumb on a phone.
- **Backdating**: forgot to log yesterday's groceries? Tap the date pill, pick
  a time, done.
- **Stats** with a real pie chart (no chart libraries — just SVG math) and a
  monthly breakdown.
- **Click-to-filter**: tap a slice or legend row to filter the log by category.
- **Range picker**: this month / pick any past month / all time.
- **Edit & delete** any expense, even moving it across months.

### 📅 Shared events
- Plan things you both want to do (yoga, gym, movie night).
- **Owner**: assign an event to any configured user, or **Both** for shared —
  color-coded everywhere.
- **Optional dates**: events can be undated ("Someday") and given a date later.
- **Two views**: list view grouped by day, or a Monday-first month calendar
  with colored dots per day.

### 🔐 Auth
- Cookie-based, simple username + password from configuration.
- Users (names, passwords, optional emoji for the login tile) are loaded from
  configuration — see [Configuring users](#-configuring-users) below.
- Persistent for a year → install as a phone PWA, never log in again.

### 🤖 REST API + interactive docs
- Every feature in the UI is also exposed as a JSON API under `/api/...`.
- Auto-generated OpenAPI spec at `/openapi/v1.json`.
- **Interactive docs at `/scalar`** — click "Try it out" and play.

### 📲 Installable (PWA)
- Manifest + service worker → "Add to home screen" on iOS/Android.
- Light & dark mode, both with a calm light-blue theme.

---

## 🧱 Tech stack

| Layer    | Choice                                         | Why                                                                 |
|----------|------------------------------------------------|---------------------------------------------------------------------|
| Runtime  | **.NET 10**                                    | Latest LTS-style toolchain.                                         |
| UI       | **Blazor Server**                              | Interactive C# end-to-end, tiny payload, perfect for low-traffic.   |
| Styling  | Hand-rolled CSS + CSS variables                | No UI framework dependency, full control, ~few KB of CSS total.     |
| API      | Minimal APIs                                   | Zero ceremony.                                                      |
| Docs     | **Scalar** + `Microsoft.AspNetCore.OpenApi`    | Built-in OpenAPI gen + a beautiful modern API explorer.             |
| Storage  | **Azure Table Storage** (or local JSON file)   | Schemaless, cheap-as-free, swappable behind `IExpenseStore`/`IEventStore`. |
| Hosting  | Azure App Service Free tier (planned)          | $0/month for two users.                                             |

The storage layer auto-detects: if `ConnectionStrings:Storage` is set, it uses
Azure Table Storage; otherwise it writes to `App_Data/*.json` next to the app.
You don't change code to switch.

---

## 🚀 Run locally

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Visual Studio 2026 (or VS Code / Rider — anything that runs .NET)

### Steps
```powershell
git clone https://github.com/<you>/household-organizer.git
cd household-organizer

# Create your local dev settings (gitignored, won't be committed)
copy Homeapp\appsettings.Development.json.example Homeapp\appsettings.Development.json
# Edit Homeapp\appsettings.Development.json and configure your users + passwords

dotnet run --project Homeapp
```

Then open <https://localhost:7xxx> (port shown in the console).

You'll be redirected to `/login` — pick a user, enter the dev password you
configured, and you're in.

The local data lives in `Homeapp/App_Data/expenses.json` and
`Homeapp/App_Data/events.json`. These survive restarts. They are
**git-ignored** — your records never leave your machine.

---

## 👤 Configuring users

Users are loaded from the `Auth:Users` configuration section. The committed
`appsettings.json` **does not contain any users** — that's intentional, so
real names and passwords never live in source control.

You configure users in **two different places** depending on the environment:

### Local development → `appsettings.Development.json`

This file is **gitignored**. Copy the bundled
`appsettings.Development.json.example` and edit it:

```json
{
  "Auth": {
    "Users": [
      { "Name": "alice", "Password": "your-dev-password", "Emoji": "🙂" },
      { "Name": "bob",   "Password": "your-dev-password", "Emoji": "🧑" }
    ]
  }
}
```

`Emoji` is optional and just decorates the login tile.

### Production (Azure) → environment variables

In **Azure App Service → Configuration → Application settings**, define one
set of variables per user. ASP.NET Core's configuration system maps
double-underscore-separated env-var names onto the config tree:

| Variable                       | Example value     |
|--------------------------------|-------------------|
| `Auth__Users__0__Name`         | `alice`           |
| `Auth__Users__0__Password`     | `<strong secret>` |
| `Auth__Users__0__Emoji`        | `🙂` (optional)    |
| `Auth__Users__1__Name`         | `bob`             |
| `Auth__Users__1__Password`     | `<strong secret>` |
| `Auth__Users__1__Emoji`        | `🧑` (optional)    |

Add as many indices (`__2__`, `__3__`, …) as you need. Real passwords live
only in App Service settings (encrypted at rest, visible only to portal
admins). Source repo never sees them.

The login screen automatically renders one tile per configured user.

---

## 🔑 API reference

| Method | Route                              | Auth | Notes                                  |
|--------|------------------------------------|------|----------------------------------------|
| POST   | `/api/auth/login`                  | anon | JSON `{ user, password }`. Sets cookie.|
| POST   | `/api/auth/logout`                 | yes  | Clears cookie.                         |
| GET    | `/api/auth/me`                     | yes  | Who am I.                              |
| GET    | `/api/expenses?scope=Month\|All&user=Both\|<userName>` | yes | List expenses. |
| POST   | `/api/expenses`                    | yes  | Body: `{ amount, category, note? }`.   |
| PUT    | `/api/expenses/{id}`               | yes  | Update one of your own.                |
| DELETE | `/api/expenses/{id}`               | yes  | Delete one of your own.                |
| GET    | `/api/stats?scope=...&user=...`    | yes  | Total + per-category breakdown.        |
| GET    | `/api/events?from=&to=&owner=`     | yes  | List with optional date / owner filter.|
| POST   | `/api/events`                      | yes  | Body: `{ title, when?, owner, note? }`.|
| PUT    | `/api/events/{id}`                 | yes  | Update.                                |
| DELETE | `/api/events/{id}`                 | yes  | Delete.                                |
| GET    | `/api/categories`                  | anon | Reference list.                        |

`user` / `owner` accept either `Both` or any configured user name.

Browse and try them all interactively at **[`/scalar`](http://localhost:5000/scalar)**.

---

## 🧠 Design decisions (the why)

- **Blazor Server over WASM** — no big WASM download, server-side state, faster
  on slow phones, and Azure F1 handles a tiny household laughingly.
- **Hand-rolled CSS over MudBlazor** — every kilobyte counts on free tier; the
  UI is small enough that we don't need a component library.
- **Table Storage over SQL** — schemaless append-only fits perfectly; Azure SQL
  cheapest tier is $5/month, Tables is fractions of a cent.
- **Pie chart from raw SVG** — no Chart.js, no JS interop. ~50 lines of C#
  computes slice geometry on a 100×100 viewBox with `r ≈ 15.915` so percentages
  map directly to `stroke-dasharray` units.
- **Same-process API + UI** — Blazor pages call `IExpenseStore` directly (no HTTP
  hop) for performance, but the REST API exists in parallel for external clients
  and learning.
- **Users come from configuration, not from code** — names, passwords, and
  emojis are loaded at startup, so the same binary works for any household.

---

## 📝 License

MIT — do whatever you want.
