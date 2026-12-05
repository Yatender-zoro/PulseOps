# PulseOps

A distributed event processing platform built using **ASP.NET Core, Clean Architecture, PostgreSQL, Redis and Docker**.

## Project Overview

PulseOps aims to provide a platform where developers can create projects, ingest application events, and process them asynchronously.

## Tech Stack

- C# / .NET 10
- ASP.NET Core Web API
- Clean Architecture
- PostgreSQL
- Entity Framework Core
- Redis
- Docker

## Architecture

- **PulseOps.Api:** HTTP endpoints, controllers and middleware.
- **PulseOps.Application:** Application services, DTOs and interfaces.
- **PulseOps.Domain:** Core entities and business rules.
- **PulseOps.Infrastructure:** Data access and external integrations.

## Current Progress

- [x] Solution and project structure
- [x] Clean Architecture project references
- [x] Project creation API
- [x] Project retrieval APIs
- [x] Dependency Injection
- [ ] PostgreSQL integration
- [ ] Entity Framework Core migrations
- [ ] JWT authentication
- [ ] API key management
- [ ] Event ingestion
- [ ] Redis integration
- [ ] Background event processing
- [ ] Dockerized deployment

## Getting Started

```bash
git clone https://github.com/Yatender-zoro/PulseOps.git
cd PulseOps
dotnet restore
dotnet build
dotnet run --project PulseOps.Api
```

This project is under active development.