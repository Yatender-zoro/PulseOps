# PulseOps

A multi-tenant event ingestion and processing platform built using **ASP.NET Core, Clean Architecture, PostgreSQL, Redis, and Docker**.

## Project Overview

PulseOps is designed to help applications ingest, store, authenticate, and asynchronously process application events.

Applications can register projects, receive unique API keys, and send events securely to PulseOps. Events are validated and persisted in PostgreSQL before being processed through a distributed background processing architecture.

## Tech Stack

- **Backend:** C#, ASP.NET Core Web API (.NET 10)
- **Architecture:** Clean Architecture
- **Database:** PostgreSQL
- **ORM:** Entity Framework Core
- **Authentication:** Custom API Key Authentication, SHA-256
- **Caching & Messaging:** Redis (planned)
- **Containerization:** Docker, Docker Compose
- **API Documentation:** Swagger / OpenAPI

## Current Features

### 1. Project Management
- Create projects.
- Retrieve all registered projects.
- Retrieve individual projects by ID.
- Unique project identification using GUIDs.

### 2. Event Ingestion
- Accept events from registered projects.
- Support flexible JSON event payloads.
- Validate incoming JSON payloads.
- Store event payloads using PostgreSQL JSONB.
- Track event lifecycle using statuses:
  - Pending
  - Processing
  - Processed
  - Failed
- Retrieve events by project ID or event ID.

### 3. API Key Authentication
- Generate cryptographically secure API keys.
- Return plaintext API keys only once during project creation.
- Store only SHA-256 API key hashes in PostgreSQL.
- Enforce unique API key hashes using database indexes.
- Custom ASP.NET Core middleware for API key validation.
- Identify projects through authenticated API keys.
- Reject requests with missing or invalid API keys.
- Secure event ingestion using the `X-API-Key` HTTP header.

## Architecture

PulseOps follows Clean Architecture principles.

```text
PulseOps
│
├── PulseOps.Api
│   ├── Controllers
│   ├── Middleware
│   └── Program.cs
│
├── PulseOps.Application
│   ├── DTOs
│   ├── Interfaces
│   ├── Security
│   └── Services
│
├── PulseOps.Domain
│   ├── Entities
│   └── Enums
│
└── PulseOps.Infrastructure
    ├── Data
    │   └── Migrations
    └── Repositories
```

### Layer Responsibilities

- **Domain:** Core entities, business rules, and event lifecycle.
- **Application:** Use cases, DTOs, interfaces, and application services.
- **Infrastructure:** PostgreSQL, EF Core, and repository implementations.
- **API:** HTTP endpoints, middleware, dependency injection, and request handling.

## API Endpoints

| Method | Endpoint | Description |
|---|---|---|
| POST | `/api/projects` | Create a project and generate an API key |
| GET | `/api/projects` | Retrieve all projects |
| GET | `/api/projects/{id}` | Retrieve project by ID |
| POST | `/api/events` | Submit an authenticated event |
| GET | `/api/projects/{projectId}/events` | Retrieve project events |
| GET | `/api/events/{id}` | Retrieve event by ID |

### Event Ingestion Example

**Request**

```http
POST /api/events
X-API-Key: pulseops_live_your_api_key
Content-Type: application/json
```

```json
{
  "eventType": "Payment",
  "payload": "{\"amount\":500,\"status\":\"Pending\"}"
}
```

The API key identifies the project automatically. Clients do not need to provide a project ID when submitting events.

## Getting Started

### Prerequisites

- .NET 10 SDK
- Docker Desktop
- Git

### 1. Clone the repository

```bash
git clone https://github.com/Yatender-zoro/PulseOps.git
cd PulseOps
```

### 2. Start PostgreSQL

```bash
docker compose up -d
```

### 3. Configure the database connection

Update `PulseOps.Api/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=pulseops;Username=pulseops_user;Password=pulseops_password"
  }
}
```

### 4. Apply database migrations

```bash
dotnet ef database update --project PulseOps.Infrastructure --startup-project PulseOps.Api
```

### 5. Run the application

```bash
dotnet run --project PulseOps.Api
```

Open Swagger to explore and test the API endpoints.

## Development Roadmap

- [x] Phase 1 – Project Management API
- [x] Phase 2 – PostgreSQL Integration with EF Core
- [x] Phase 3 – Event Ingestion API
- [x] Phase 4 – API Key Authentication
- [ ] Phase 5 – Redis Integration
- [ ] Phase 6 – Background Event Processing Workers
- [ ] Phase 7 – Retry Mechanism and Failure Handling
- [ ] Phase 8 – Monitoring and Logging
- [ ] Phase 9 – Distributed Worker Scaling

## Future Vision

The goal is to evolve PulseOps into a scalable event-processing platform where multiple applications can securely publish events and distributed background workers can process them asynchronously.

Planned processing architecture:

```text
Client Applications
        |
        v
ASP.NET Core API
        |
        v
API Key Authentication
        |
        v
PostgreSQL (Event Storage)
        |
        v
Redis (Message Queue)
        |
        v
Background Workers
        |
        v
Event Processing & Retry
```

## Author

**Yatender Kumar**

- GitHub: https://github.com/Yatender-zoro
