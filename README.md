# 🎟️ EventHub – Event Management System

Full-stack **.NET 8** application for *XYZ Events Pvt Ltd* (Wipro COE .NET Capstone, individual project).
It replaces manual Excel/e-mail/Teams registration with a secure platform featuring **role-based access**, **capacity control with waitlist**, **booking history** and **reports**.

![CI](https://github.com/shivika030/EventHub/actions/workflows/ci.yml/badge.svg)

**Live demo:** [https://eventhub-shivika030-fhasdmcwbkb9cnea.eastasia-01.azurewebsites.net](https://eventhub-shivika030-fhasdmcwbkb9cnea.eastasia-01.azurewebsites.net) · **API docs:** [/swagger](https://eventhub-shivika030-fhasdmcwbkb9cnea.eastasia-01.azurewebsites.net/swagger) · **Health:** [/health](https://eventhub-shivika030-fhasdmcwbkb9cnea.eastasia-01.azurewebsites.net/health)

---

## Problems solved
| Problem (before) | Solution |
|---|---|
| Duplicate registrations | A user cannot hold two active bookings for the same event (HTTP 409) |
| No seat/capacity control | Bookings are *Confirmed* until capacity is reached, then *Waitlisted*; cancellations auto-promote the oldest waitlisted booking |
| No secure login / roles | JWT authentication + role-based authorization (Super Admin, Organiser, Participant); BCrypt password hashing |
| Hard to track participants / reports | Attendee list with check-in, and a dashboard with fill-rate, top events and bookings by category |

## Roles & features
| Feature | Participant | Organiser | Super Admin |
|---|:--:|:--:|:--:|
| Register / login / profile / password reset | ✅ | ✅ | ✅ |
| Browse & search published events | ✅ | ✅ | ✅ |
| Book, cancel booking, view history | ✅ | ✅ | ✅ |
| In-app notifications (confirm, waitlist, promotion, cancellation) | ✅ | ✅ | ✅ |
| Create / edit / publish / cancel / delete **own** events | | ✅ | ✅ (all events) |
| View attendees & mark check-in | | ✅ (own) | ✅ (all) |
| Dashboard / reports | | ✅ (own) | ✅ (global) |
| Manage users & roles | | | ✅ |

Event lifecycle: `Draft → Published → Completed` (automatic after end time) or `Cancelled`.

## Architecture
```
 Browser (SPA – wwwroot: HTML/CSS/JS, role-based UI)
        │  JSON + JWT (Authorization: Bearer …)
        ▼
 ┌──────────────────────── ASP.NET Core 8 Web API ─────────────────────────┐
 │ Controllers  (thin: routing, [Authorize(Roles=…)], map HTTP ⇄ services)   │
 │ Services     (business rules: Auth, Event, Booking, Report, User, Notif.) │
 │ Domain       (entities + enums: User, Event, Booking, Notification)       │
 │ Data         (EF Core DbContext, seeding)                                 │
 │ Middleware   (global exception → clean JSON errors)                       │
 └───────────────────────────────┬───────────────────────────────────────────┘
                                 ▼
                SQLite (local / quick Azure)  |  Azure SQL (SQL Server)
```
**Key decisions**
* *Layered structure with service layer* – controllers contain no business logic, which keeps rules (capacity, waitlist, ownership) unit-testable.
* *EF Core `DbContext` as unit-of-work/repository* – it already implements both patterns; an extra repository layer would only add boilerplate.
* *JWT with short claim names* (`sub`, `role`, `email`, `name`); role checks via `[Authorize(Roles = …)]` **and** ownership checks inside services (an organiser can only touch their own events).
* *Provider switch* – `DatabaseProvider` = `Sqlite` | `SqlServer`, so the same code runs locally and on Azure SQL.
* *No secrets in source control* – `Jwt:Key` and connection strings come from environment variables / Azure App Settings (a random key is generated automatically in Development).

## Tech stack
ASP.NET Core 8 Web API · EF Core 8 · JWT Bearer · BCrypt.Net · Swagger/OpenAPI · xUnit + EF InMemory · Vanilla JS SPA · GitHub Actions · Azure App Service (+ Azure SQL optional)

## Run locally
Prerequisite: [.NET 8 SDK](https://dotnet.microsoft.com/download).
```bash
git clone https://github.com/shivika030/EventHub.git
cd EventHub
dotnet run --project src/EventHub.Api
# open http://localhost:5080   (Swagger: /swagger)
```
Demo accounts (seeded):

| Role | Email | Password |
|---|---|---|
| Super Admin | admin@eventhub.com | Admin@123 |
| Organiser | organiser@eventhub.com | Organiser@123 |
| Participant | participant@eventhub.com | Participant@123 |

Run tests: `dotnet test`

## Configuration
| Setting | Purpose |
|---|---|
| `Jwt__Key` | **Required in production** (32+ chars). Env var / Azure App Setting |
| `DatabaseProvider` | `Sqlite` (default) or `SqlServer` |
| `ConnectionStrings__Default` | DB connection string |
| `SeedDemoData` | `true`/`false` – create demo users & events on first run |
| `Cors__Origins__0` | Allowed origin if a separate frontend is hosted elsewhere |

## API overview
| Area | Endpoints |
|---|---|
| Auth | `POST /api/auth/register` · `login` · `forgot-password` · `reset-password` · `GET/PUT /api/auth/me` |
| Events | `GET /api/events` (public) · `GET /api/events/{id}` · `GET /api/events/manage` · `POST /api/events` · `PUT /api/events/{id}` · `POST /api/events/{id}/publish` · `POST /api/events/{id}/cancel` · `DELETE /api/events/{id}` |
| Bookings | `POST /api/bookings` · `GET /api/bookings/mine` · `DELETE /api/bookings/{id}` · `GET /api/bookings/event/{eventId}` · `POST /api/bookings/{id}/checkin` |
| Reports | `GET /api/reports/dashboard` |
| Users (admin) | `GET /api/users` · `PUT /api/users/{id}/role` |
| Notifications | `GET /api/notifications` · `POST /api/notifications/read-all` |

## CI/CD (GitHub Actions)
* **`ci.yml`** – on every push/PR to `main`/`develop`: restore → build (Release) → unit tests with coverage → publish artifact. A failing test fails the workflow.
* **`deploy-azure.yml`** – on push to `main`: build + test → deploy to Azure App Service using a publish-profile secret (`AZURE_WEBAPP_PUBLISH_PROFILE`).
* Step-by-step setup: [`docs/AZURE_DEPLOYMENT.md`](docs/AZURE_DEPLOYMENT.md)

## Git workflow
`main` (production, auto-deployed) ← `develop` ← `feature/*` branches via pull requests. Commits are small and use clear messages (`feat:`, `fix:`, `test:`, `docs:`, `ci:`).

## Known limitations / future work
* Seat booking is checked in application code; for very high concurrency add a `RowVersion` concurrency token or a serializable transaction.
* Reset tokens are returned in the API response for demo purposes; production should e-mail them.
* Event reminders (scheduled e-mails) could be added with a hosted `BackgroundService`.
