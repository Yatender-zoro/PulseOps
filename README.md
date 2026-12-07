# PulseOps

**A Multi-Tenant Event Ingestion and Processing Platform**

PulseOps is a backend platform built using ASP.NET Core and Clean Architecture. It allows applications to register as projects, submit events through REST APIs, and persist those events for future asynchronous processing.

The long-term goal is to build a scalable event-processing system with Redis, background workers, retry mechanisms, and distributed processing.

## Current Features

- Project registration and management APIs.
- Clean Architecture with separate Domain, Application, Infrastructure, and API layers.
- PostgreSQL database integration using Entity Framework Core.
- Event ingestion API for registered projects.
- JSON payload validation.
- Event persistence using PostgreSQL JSONB.
- Event status tracking (`Pending`, `Processing`, `Processed`, `Failed`).
- Retrieve events by ID or project ID.
- Docker-based PostgreSQL setup.

## Tech Stack

| Technology | Purpose |
|---|---|
| C# / .NET 10 | Backend development |
| ASP.NET Core Web API | REST API endpoints |
| Clean Architecture | Separation of concerns |
| Entity Framework Core | ORM and database operations |
| PostgreSQL | Persistent data storage |
| Redis | Planned event queue |
| Docker | Containerization |
| Swagger | API documentation and testing |

## Architecture

```text
PulseOps
│
├── PulseOps.Api
│   ├── Controllers
│   └── Program.cs
│
├── PulseOps.Application
│   ├── DTOs
│   ├── Interfaces
│   └── Services
│
├── PulseOps.Domain
│   ├── Entities
│   └── Enums
│
└── PulseOps.Infrastructure
    ├── Data
    ├── Repositories
    └── Migrations
```

### Layer Responsibilities

- **API:** Handles HTTP requests, controllers, and dependency injection.
- **Application:** Contains application services, DTOs, and repository interfaces.
- **Domain:** Contains core business entities and domain rules.
- **Infrastructure:** Implements database operations and external integrations.

## Database Design

### Projects

Represents applications registered with PulseOps.

- Id
- Name
- Description
- CreatedAtUtc

### Events

Represents events submitted by registered projects.

- Id
- ProjectId (Foreign Key)
- EventType
- Payload (JSONB)
- Status
- ReceivedAtUtc
- ProcessedAtUtc

Each event belongs to a project, allowing events to be associated with their originating application.

## API Endpoints

### Project APIs

| Method | Endpoint | Description |
|---|---|---|
| POST | `/api/projects` | Create a project |
| GET | `/api/projects` | Retrieve all projects |
| GET | `/api/projects/{id}` | Retrieve a project |

### Event APIs

| Method | Endpoint | Description |
|---|---|---|
| POST | `/api/projects/{projectId}/events` | Submit an event |
| GET | `/api/projects/{projectId}/events` | Retrieve project events |
| GET | `/api/events/{id}` | Retrieve an event by ID |

### Example Event Request

**POST** `/api/projects/{projectId}/events`

```json
{
  "eventType": "Payment",
  "payload": "{\"Amount\":\"500\",\"Status\":\"Pending\"}"
}
```

A successful request returns `201 Created` and the stored event information.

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

### 3. Configure the database

Set the `DefaultConnection` connection string in:

`PulseOps.Api/appsettings.json`

Use your local PostgreSQL credentials.

### 4. Apply database migrations

```bash
dotnet ef database update --project PulseOps.Infrastructure --startup-project PulseOps.Api
```

### 5. Run the API

```bash
dotnet run --project PulseOps.Api
```

Open the Swagger URL printed in the terminal and append `/swagger` if needed.

## Development Roadmap

- [x] Phase 1: Project Management API with in-memory storage
- [x] Phase 2: PostgreSQL integration using EF Core and Docker
- [x] Phase 3: Event Ingestion API and persistence
- [ ] Phase 4: API Key Authentication
- [ ] Phase 5: Redis Integration and Event Queuing
- [ ] Phase 6: Background Workers and Asynchronous Processing
- [ ] Phase 7: Retry Mechanism and Failure Handling
- [ ] Phase 8: Monitoring and Event Processing Dashboard
- [ ] Phase 9: Distributed Worker Scaling

## Future Vision

PulseOps aims to provide a common event-processing infrastructure for applications such as:

- E-commerce systems
- Payment applications
- Inventory management systems
- Attendance platforms
- IoT applications

The platform will eventually support asynchronous event processing, independent workers, retry handling, and scalable event distribution.

**Note:** API key authentication, Redis-based queuing, background workers, and distributed processing are planned features and are not yet implemented.

## Author

**Yatender Kumar**

GitHub: [Yatender-zoro](https://github.com/Yatender-zoro)
