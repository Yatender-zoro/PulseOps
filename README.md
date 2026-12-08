# PulseOps 🚀
### Distributed Event Processing & Monitoring Platform

PulseOps is a backend-focused event processing platform built using ASP.NET Core, PostgreSQL, Redis, and Docker. It is designed to help applications ingest events securely, process them asynchronously, and handle failures reliably.

The project focuses on backend engineering concepts such as Clean Architecture, API key authentication, distributed processing, message queues, retry mechanisms, and fault tolerance.

---

## 🛠️ Tech Stack

| Category | Technologies |
|---|---|
| Backend | C#, ASP.NET Core Web API (.NET 10) |
| Architecture | Clean Architecture |
| Database | PostgreSQL |
| ORM | Entity Framework Core |
| Message Queue | Redis Streams |
| Caching / Messaging | Redis |
| Authentication | API Key Authentication |
| Containerization | Docker, Docker Compose |
| Version Control | Git & GitHub |

---

## ✨ Features Implemented

### 1. Project Management
- Create and retrieve projects.
- Project-based API key generation.
- Secure API key storage using hashing.

### 2. API Key Authentication
- Custom ASP.NET Core middleware for API key authentication.
- Validates incoming requests using the `X-API-Key` header.
- Retrieves the associated project information.
- Rejects unauthorized requests.

### 3. Event Ingestion
- Accepts events through REST APIs.
- Associates events with their respective projects.
- Persists event information in PostgreSQL.
- Publishes events to Redis Streams for asynchronous processing.

### 4. Redis Stream Consumer
- Implemented a background consumer using ASP.NET Core `BackgroundService`.
- Uses Redis Consumer Groups for message consumption.
- Processes events asynchronously.
- Updates event processing status in PostgreSQL.

### 5. Fault Tolerance & Message Recovery
- Implements pending message recovery using `StreamAutoClaimAsync`.
- Automatically reclaims messages left pending by inactive consumers.
- Configurable idle time before message recovery.
- Supports batch-based message consumption.

### 6. Retry Mechanism
- Implements retry tracking using Redis Hashes.
- Maximum of 3 processing attempts per message.
- Failed messages remain pending until successfully processed or moved to the DLQ.
- Retry metadata is cleaned up after successful processing.

### 7. Dead Letter Queue (DLQ)
- Failed messages are moved to a dedicated Redis Stream after exhausting retry attempts.
- Stores the original stream entry ID, failure reason, and attempt count.
- Uses Redis Lua scripting to atomically prevent duplicate DLQ entries.
- Acknowledges the original message after successful DLQ insertion.

### 8. Reliable Message Acknowledgement
- Separates PostgreSQL processing failures from Redis acknowledgement failures.
- A failed Redis acknowledgement does not incorrectly consume the processing retry budget.
- Preserves pending messages when acknowledgement fails.
- Handles retry metadata cleanup separately.

---

## 🏗️ Architecture

PulseOps follows Clean Architecture principles, separating business logic, application services, infrastructure, and API concerns.

```text
PulseOps/
│
├── PulseOps.API/
│   ├── Controllers/
│   ├── Middleware/
│   ├── BackgroundServices/
│   └── Program.cs
│
├── PulseOps.Application/
│   ├── DTOs/
│   ├── Interfaces/
│   └── Services/
│
├── PulseOps.Domain/
│   ├── Entities/
│   └── Enums/
│
└── PulseOps.Infrastructure/
    ├── Data/
    ├── Repositories/
    └── Redis/
```

### Event Processing Flow

```text
Client Application
       |
       v
ASP.NET Core API
       |
       v
API Key Middleware
       |
       v
Event Ingestion
       |
       +-------> PostgreSQL
       |
       v
Redis Streams
       |
       v
Consumer Group
       |
       v
Background Event Consumer
       |
       v
PostgreSQL Processing
       |
       +-------> Success --> Redis ACK
       |
       +-------> Failure
                    |
                    v
                Retry (3 attempts)
                    |
                    v
                   DLQ
```

---

## 🔄 Redis Reliability Mechanism

PulseOps uses Redis Streams to support reliable asynchronous event processing.

| Mechanism | Implementation |
|---|---|
| Message consumption | Redis Consumer Groups |
| Batch processing | Batch size of 10 |
| Pending recovery | `StreamAutoClaimAsync` |
| Recovery idle time | 1 minute |
| Retry tracking | Redis Hash |
| Maximum attempts | 3 |
| Dead Letter Queue | Dedicated Redis Stream |
| Duplicate DLQ prevention | Redis Lua Script |
| Message acknowledgement | `XACK` |

### Failure Handling

1. Consumer receives an event.
2. Event is processed and marked as processed in PostgreSQL.
3. On failure, the retry counter is incremented.
4. After 3 failed attempts, the message is moved to the DLQ.
5. If a consumer crashes, another active consumer can reclaim its pending messages after the configured idle time.

---

## 🐳 Running Locally

### Prerequisites

- .NET 10 SDK
- Docker Desktop
- Git
- VS Code (recommended)

### 1. Clone the Repository

```bash
git clone https://github.com/Yatender-zoro/PulseOps.git
cd PulseOps
```

### 2. Start Infrastructure

Start the PostgreSQL and Redis containers using Docker Compose.

```bash
docker compose up -d
```

### 3. Configure Application

Configure the PostgreSQL and Redis connection strings in your application configuration.

Ensure sensitive credentials are not committed to GitHub.

### 4. Apply Database Migrations

Run the Entity Framework Core migrations against your configured PostgreSQL database.

### 5. Build the Project

```bash
dotnet build
```

### 6. Run the API

```bash
dotnet run --project PulseOps.API
```

---

## 🧪 Reliability Testing

The Redis consumer's recovery and failure-handling mechanisms have been manually tested.

Verified scenarios:

- Pending message recovery after consumer inactivity.
- Automatic retry tracking.
- Maximum retry attempts.
- Dead Letter Queue insertion.
- Duplicate DLQ prevention through Redis Lua scripting.
- Original message acknowledgement after DLQ insertion.
- Pending message ownership transfer to the active consumer.

---

## 🚧 Upcoming Improvements

- [ ] React + TypeScript frontend dashboard.
- [ ] Event processing analytics and monitoring.
- [ ] Redis caching optimization.
- [ ] Automatic API key injection using frontend interceptors.
- [ ] Rate limiting and throttling.
- [ ] Multiple worker instances and distributed processing.
- [ ] Improved observability with structured logging and metrics.
- [ ] CI/CD pipeline.
- [ ] Load testing and performance benchmarking.

---

## 🎯 Project Objective

The goal of PulseOps is to explore real-world backend engineering challenges and build a reliable, scalable event processing system.

Rather than focusing only on CRUD operations, this project emphasizes asynchronous processing, fault tolerance, distributed systems concepts, and production-oriented backend design.

**Status:** Active Development 🚀

**Developer:** Yatender Kumar

**GitHub:** https://github.com/Yatender-zoro