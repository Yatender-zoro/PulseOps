FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY PulseOps.slnx ./
COPY PulseOps.Api/PulseOps.Api.csproj PulseOps.Api/
COPY PulseOps.Application/PulseOps.Application.csproj PulseOps.Application/
COPY PulseOps.Domain/PulseOps.Domain.csproj PulseOps.Domain/
COPY PulseOps.Infrastructure/PulseOps.Infrastructure.csproj PulseOps.Infrastructure/
RUN dotnet restore PulseOps.Api/PulseOps.Api.csproj
COPY . .
RUN dotnet publish PulseOps.Api/PulseOps.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "PulseOps.Api.dll"]
