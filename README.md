# Task Manager API (ASP.NET Core 8)

REST API for managing personal tasks. JWT authentication with refresh tokens, EF Core + SQL Server,
per-user authorization, filtering / sorting / pagination, FluentValidation, global exception handling, logging, Swagger, and tests.

## Features
- Register / login / refresh token (rotation) / logout
- Tasks CRUD, each user sees only their own tasks
- Priority (Low, Medium, High), status (Todo, InProgress, Done), due date
- Search, filter by status/priority, sort, pagination
- DTOs, FluentValidation, centralized error handling (ProblemDetails), logging
- 17 automated tests (unit + integration)

## Requirements
- .NET 8 SDK
- SQL Server (LocalDB on Windows is enough, or any SQL Server / Docker container)

## Run
```bash
cd TaskManager.Api
# 1) set a real JWT key (32+ chars) with user-secrets, do not commit it
dotnet user-secrets init
dotnet user-secrets set "Jwt:Key" "put-a-long-random-secret-at-least-32-chars"
# 2) change ConnectionStrings:DefaultConnection in appsettings.json if you don't use LocalDB
# 3) run (the database is created automatically in Development)
dotnet run
```
Open `http://localhost:5224/swagger`.

Using Docker SQL Server instead of LocalDB:
```bash
docker run -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='Your_password123' -p 1433:1433 -d mcr.microsoft.com/mssql/server:2022-latest
# connection string:
# Server=localhost,1433;Database=TaskManagerDb;User Id=sa;Password=Your_password123;TrustServerCertificate=True
```

## Tests
```bash
dotnet test
```

## Endpoints
| Method | Route | Auth | Description |
|---|---|---|---|
| POST | /api/auth/register | no | create account |
| POST | /api/auth/login | no | get tokens |
| POST | /api/auth/refresh | no | new tokens from a refresh token |
| POST | /api/auth/logout | no | revoke a refresh token |
| GET | /api/tasks | yes | list (status, priority, search, sortBy, descending, page, pageSize) |
| GET | /api/tasks/{id} | yes | one task |
| POST | /api/tasks | yes | create |
| PUT | /api/tasks/{id} | yes | update |
| DELETE | /api/tasks/{id} | yes | delete |

See `EXPLANATION.md` for the full walkthrough of every part.
