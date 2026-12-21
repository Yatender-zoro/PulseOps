# PulseOps

PulseOps is a distributed event ingestion and processing platform built with ASP.NET Core 10, PostgreSQL, Entity Framework Core, Redis Streams, and a React/TypeScript dashboard.

## Features

- Project scoped ingestion keys. Only a SHA-256 hash is stored; full keys are returned once at creation or rotation.
- PostgreSQL event persistence followed by Redis Stream publishing.
- Redis Consumer Groups with automatic group initialization, competing worker instances, pending message recovery, three processing attempts, and a DLQ.
- Idempotent PostgreSQL processing updates. Repeated deliveries preserve the first successful `ProcessedAtUtc` value.
- Atomic duplicate prevention for DLQ insertion and replay using Redis Lua scripts.
- Admin key protection for management endpoints, API rate limiting for ingestion, short lived Redis response caching, and health checks.
- Responsive dashboard for metrics, projects, key rotation, events, and DLQ review/replay.
- Docker Compose deployment with PostgreSQL and Redis health checks, and GitHub Actions build checks.

## Architecture

```mermaid
flowchart LR
  Client[Client application] -->|X-API-Key| API[ASP.NET Core API]
  UI[React dashboard] -->|X-Admin-Key| API
  API --> PG[(PostgreSQL)]
  API -->|XADD| Stream[(Redis event stream)]
  Stream --> Group[Consumer group: pulseops-workers]
  Group --> Worker[BackgroundService workers]
  Worker -->|conditional idempotent update| PG
  Worker -->|XACK after database commit| Stream
  Worker -->|after 3 failures| DLQ[(Dead letter stream)]
  API --> Cache[(Redis response cache)]
```

Each API process joins the same Redis consumer group with a unique consumer name. Redis pending entries are claimed after one minute idle. PostgreSQL serializes updates to the same event row, and the conditional update ensures concurrent duplicate deliveries converge on the processed state. Delivery is at least once: a committed database update followed by an uncertain Redis acknowledgement can cause the same stream entry to be delivered again. The current database operation is idempotent for that case.

The database and Redis cannot share one atomic transaction. Event ingestion persists to PostgreSQL and then publishes to Redis, so a process failure between those operations can leave a pending database row without a stream entry. An outbox is a future improvement if this ingestion gap must be eliminated.

## Run with Docker Compose

Requirements: Docker Desktop with Compose.

1. Create a local environment file:

   ```powershell
   Copy-Item .env.example .env
   ```

2. Fill in `POSTGRES_PASSWORD` and `ADMIN_API_KEY` in `.env` with long random secrets. Compose refuses to start while either value is empty.

3. Build and start all services:

   ```powershell
   docker compose up --build -d
   ```

   To run two extra worker instances in the same Redis consumer group, use `docker compose up --build -d --scale worker=2`. The API service has `Worker__Enabled=false`; each separate Compose worker container enables the existing `EventConsumerService`.

4. Open the dashboard at [http://localhost:3000](http://localhost:3000), enter `ADMIN_API_KEY` in **Settings**, and manage the workspace. Swagger is available at [http://localhost:8080/swagger](http://localhost:8080/swagger).

The API applies EF Core migrations at startup. Compose waits for PostgreSQL and Redis health checks before starting the API. PostgreSQL and Redis remain on the private Compose network; only the API and dashboard ports are published. The database volume persists across restarts. `docker compose down -v` deletes that volume and all stored data; use it only when you intend to reset the database.

### Render background worker

For a Render deployment that runs the worker inside the API instance, set the API service environment variable `Worker__Enabled=true`. ASP.NET Core maps this double-underscore variable to `Worker:Enabled`; the API then starts the existing Redis stream consumer as a hosted service. Do not create a separate worker service for this mode. The local Compose API keeps it disabled and the Compose worker container enables it.

### Vercel frontend and Render API

Set the Vercel project **Root Directory** to `PulseOps.Web`. Leave `VITE_API_BASE_URL` unset so the frontend uses relative API URLs; `vercel.json` rewrites `/api/*` and `/swagger/*` requests through Vercel to the Render API, making browser requests same-origin. On Render, set `Frontend__Origin` to `https://pulseops-dashboard-yatender.vercel.app` exactly, with no trailing slash.

### Local development without containers

Run PostgreSQL and Redis locally, set configuration using environment variables or .NET user secrets, then start the API and UI:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=pulseops;Username=pulseops;Password=<your-local-password>"
$env:Redis__ConnectionString = "localhost:6379"
$env:Admin__ApiKey = "<your-local-admin-key>"
$env:Frontend__Origin = "http://localhost:3000"
dotnet run --project PulseOps.Api
```

In another terminal:

```powershell
Set-Location PulseOps.Web
$env:VITE_API_BASE_URL = "http://localhost:5092"
npm ci
npm run dev
```

Set `VITE_API_BASE_URL` to the API address shown by the ASP.NET launch profile. Do not commit local secrets.

## API overview

Management routes require `X-Admin-Key`, configured with `Admin__ApiKey`. Event ingestion uses a project key in `X-API-Key`.

| Method | Route | Purpose |
|---|---|---|
| `POST` | `/api/projects` | Create a project and receive its ingestion key once |
| `GET` | `/api/projects` | List project metadata |
| `GET` | `/api/projects/{id}` | Project details |
| `POST` | `/api/projects/{id}/api-key/rotate` | Revoke the previous key and return a new one once |
| `POST` | `/api/events` | Ingest an event using `X-API-Key` |
| `GET` | `/api/events?projectId=&status=&limit=` | Filter events |
| `GET` | `/api/events/{id}` | Event details |
| `GET` | `/api/dashboard/summary` | Event counts, success rate, and recent activity |
| `GET` | `/api/dead-letter?limit=` | Browse DLQ entries |
| `POST` | `/api/dead-letter/{stream-entry-id}/replay` | Replay a DLQ entry idempotently |
| `GET` | `/health` | PostgreSQL and Redis connectivity check |

Ingestion is limited to 60 requests per minute per project, per API process by default. Configure `RateLimit__EventsPerMinute` to change the limit. Redis response cache TTLs are 5 seconds for event/dashboard views and 30 seconds for projects.

## Verification

`PulseOps.Tests` is the automated test project. The following verification notes describe earlier local checks:

- `dotnet build PulseOps.slnx --no-restore -c Release` — passed with no warnings.
- `npm run build` in `PulseOps.Web` — passed.
- `dotnet list PulseOps.slnx package --vulnerable --include-transitive --no-restore` — no vulnerable packages reported.
- `docker compose config --quiet` — passed with required environment values supplied.
- Docker image builds and end-to-end behavior could not be run here because the Docker Desktop daemon was unavailable.

## Automated tests

`PulseOps.Tests` is an xUnit test project included in `PulseOps.slnx`, so `dotnet test` discovers and runs it with the solution. Unit tests use Moq for repository and publisher boundaries and do not require PostgreSQL, Redis, Docker, production credentials, or Compose volumes. The project also references Testcontainers PostgreSQL and Redis packages for isolated integration tests; those integration scenarios are not yet implemented. `Microsoft.AspNetCore.Mvc.Testing` is available for future full-host API tests.

Run the unit suite with:

```powershell
dotnet test PulseOps.slnx -c Release
```

The current suite covers project creation and retrieval, generated API-key hash persistence, ingestion middleware acceptance and rejection, admin-key acceptance and rejection, valid event persistence-before-publish ordering, invalid JSON rejection, and the current publish-failure behavior. Worker consumer-group reliability, Lua concurrency/DLQ/replay behavior, PostgreSQL repository idempotency, HTTP rate limiting, and full API integration remain test gaps. Testcontainers integration tests should use disposable containers and be skipped or separately selected when Docker is unavailable.

## Known limitations

- The rate limiter is process-local. With multiple API replicas, each replica has its own allowance; use a shared gateway or distributed limiter for a strict cluster-wide quota.
- The consumer provides at-least-once delivery. Conditional PostgreSQL updates protect the current processing operation, but future external side effects must also be idempotent.
- PostgreSQL persistence followed by Redis publish has a failure window. A transactional outbox would close it.
- Event rows moved to the Redis DLQ are not currently changed to `Failed` in PostgreSQL; the dashboard includes DLQ entries in its failed count.
- The repository currently has no automated integration tests for Redis/PostgreSQL failure scenarios.
- TLS termination should be configured for public deployments; the provided Compose setup is intended for local demonstration and publishes HTTP endpoints.

## CI

![CI](https://github.com/Yatender-zoro/PulseOps/actions/workflows/ci.yml/badge.svg?branch=main)

The GitHub Actions workflow at `.github/workflows/ci.yml` runs on every push to `main` and every pull request targeting `main`. Build and test jobs run on both event types. A separate publish job has `packages: write` permission only on pushes to `main`; it publishes API and frontend images to GHCR without deploying the application.

The workflow runs three jobs:

1. **.NET build and tests** sets up .NET 10, restores the solution, caches NuGet packages, builds in Release, and runs the xUnit suite. Any test failure fails CI.
2. **Frontend type check and build** sets up Node.js 22, installs from `package-lock.json` with `npm ci`, and runs `npm run build`. The build script runs TypeScript project checks (`tsc -b`) before Vite creates the production bundle; the project has no separate lint script.
3. **Docker image builds** validates the API, Worker, and frontend Docker images with the repository's build contexts. API and Worker share the API Dockerfile and are built as separate image targets for validation. This job does not log in or push. Image builds use GitHub Actions layer caching and do not need Compose runtime secrets.
4. **Publish production images** runs only after the other jobs pass on a push to `main`. It logs in to GHCR with the job-scoped `GITHUB_TOKEN` permission and publishes `ghcr.io/yatender-zoro/pulseops-api` and `ghcr.io/yatender-zoro/pulseops-frontend`, each tagged with the commit SHA and `latest`. Pull requests never publish images.

Run the same checks locally from the repository root:

```powershell
dotnet restore PulseOps.slnx
dotnet build PulseOps.slnx --configuration Release --no-restore
dotnet test PulseOps.slnx --configuration Release --no-build --no-restore
Push-Location PulseOps.Web
npm ci
npm run build
Pop-Location
docker build -f PulseOps.Api/Dockerfile -t pulseops-api:ci .
docker build -f PulseOps.Api/Dockerfile -t pulseops-worker:ci .
docker build -f PulseOps.Web/Dockerfile -t pulseops-frontend:ci PulseOps.Web
```

The Docker commands validate image construction only; they do not start Compose services, require production secrets, or deploy anything.
