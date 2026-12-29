# EnterpriseERP

Enterprise ERP backend built with ASP.NET Core 10, Entity Framework Core 10 and PostgreSQL (Neon).

## Configuration

The API reads its database connection from `ConnectionStrings:Neon` or `NEON_DATABASE_URL`.

For local development, keep credentials out of source control with .NET User Secrets:

```bash
dotnet user-secrets set "ConnectionStrings:Neon" "postgresql://USER:PASSWORD@HOST/DATABASE?sslmode=require" --project EnterpriseERP.Api/EnterpriseERP.Api.csproj
```

Replace the placeholders with the Neon pooled connection URL. The application accepts either a PostgreSQL URL copied from Neon or an Npgsql ADO.NET connection string. Prefer Neon's pooled endpoint for normal API traffic.

For deployment, set the environment variable `ConnectionStrings__Neon` (or `NEON_DATABASE_URL`) in the hosting provider's secret/environment settings. Do not commit credentials or put them in `appsettings.json`.

## Run

```bash
dotnet restore EnterpriseERP.slnx
dotnet run --project EnterpriseERP.Api/EnterpriseERP.Api.csproj
```

Endpoints:
- `GET /` API status
- `GET /health/live` process liveness (does not require the database)
- `GET /health/ready` database readiness (executes read-only `SELECT 1`)

OpenAPI is exposed in Development at `/openapi/v1.json`.

## Database safety

Startup does not call `EnsureCreated`, `Migrate`, or execute DDL. The initial DbContext is intentionally empty until the existing Neon schema is reviewed and mapped. The readiness probe only runs `SELECT 1`.

## Connection and resource management

A singleton `NpgsqlDataSource` owns the Npgsql connection pool. EF Core DbContext pooling reuses context instances. Retry-on-transient-failure is enabled for brief transient network/database errors. Pool size is capped at 20 per API process by default; tune it against the Neon compute and total number of application instances.
