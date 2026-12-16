# Task Manager API

A RESTful Task Management API built with **ASP.NET Core 8**, **Entity Framework Core**, and **SQL Server**. It has JWT authentication with refresh tokens, per-user task isolation, filtering, sorting, pagination, validation, and automated tests.

## Features

- **Authentication**: register, login, refresh token rotation, logout
- **JWT access tokens** (short-lived) and **refresh tokens** (stored hashed with SHA-256, never in plain text)
- **Task CRUD**: title, description, status, priority, due date
- **Per-user authorization**: every user can only see and change their own tasks
- **Search, filter, sort, and pagination** on the task list
- **DTOs** to keep API contracts separate from database entities
- **FluentValidation** for request validation
- **Global exception handling** with standard `ProblemDetails` responses
- **Logging** through `ILogger`
- **Swagger / OpenAPI** documentation
- **17 automated tests** (unit and integration, xUnit)

## Tech Stack

| Area | Technology |
|---|---|
| Framework | ASP.NET Core 8 (Web API, controllers) |
| ORM | Entity Framework Core 8 |
| Database | SQL Server |
| Auth | JWT Bearer + refresh tokens |
| Validation | FluentValidation |
| Docs | Swagger (Swashbuckle) |
| Tests | xUnit + EF Core InMemory |

## Project Structure

```
TaskManager.sln
├── .gitignore           # bin/obj, user files, .env
├── EXPLANATION.md       # walkthrough of the project (Arabic)
├── TaskManager.Api
│   ├── Controllers      # HTTP endpoints (Auth, Tasks)
│   ├── Models           # Entities: User, TaskItem, RefreshToken
│   ├── DTOs             # Request / response objects
│   ├── Data             # AppDbContext
│   ├── Services         # Auth, token and task logic
│   ├── Validators       # FluentValidation rules
│   ├── Middleware       # Global exception handling
│   ├── Exceptions       # Custom exceptions
│   ├── Migrations       # EF Core migrations
│   └── Program.cs
└── TaskManager.Tests    # Unit + integration tests
```

## Getting Started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server (LocalDB on Windows, or SQL Server in Docker)
- Optional: [dotnet-ef](https://learn.microsoft.com/ef/core/cli/dotnet) tool

### 1. Clone

```bash
git clone https://github.com/MohmedFahmy/TaskManager.git
cd TaskManager/TaskManager.Api
```

### 2. Configure the JWT secret

The `Jwt:Key` in `appsettings.json` is a placeholder that only exists so a fresh clone starts. Replace it locally and never commit a real key. Use user-secrets for local development:

```bash
dotnet user-secrets init
dotnet user-secrets set "Jwt:Key" "put-a-long-random-secret-at-least-32-chars"
```

In production, set it as an environment variable: `Jwt__Key`. The key must be at least 32 characters or the app refuses to start.

### 3. Configure the database (change the server name)

The repository ships this connection string in `TaskManager.Api/appsettings.json`:

```
Server=localhost;Database=TaskManagerDb;Trusted_Connection=True;TrustServerCertificate=True
```

**`Server=localhost` is a placeholder: you must change the `Server=` part to the name of your own SQL Server instance before the API can connect.** The app does not start until this points at a server you can reach.

| Where your SQL Server runs | `Server=` value |
|---|---|
| LocalDB (installed with Visual Studio) | `(localdb)\MSSQLLocalDB` |
| Default local instance | `localhost` or `.` |
| Named instance, for example SQLEXPRESS | `localhost\SQLEXPRESS` |
| A remote server | `your-server-name` or `your-server.database.windows.net` |

A LocalDB setup therefore becomes:

```
Server=(localdb)\MSSQLLocalDB;Database=TaskManagerDb;Trusted_Connection=True;TrustServerCertificate=True
```

`Trusted_Connection=True` means Windows authentication, so no password sits in the file. If your server uses SQL authentication instead, replace it with `User Id=...;Password=...`. To keep the password out of the file entirely, set the whole string as `ConnectionStrings__DefaultConnection` in user-secrets or as an environment variable; it overrides `appsettings.json`.

Prefer SQL Server in Docker? Start a container and use the matching connection string:

```bash
docker run -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='Your_password123' \
  -p 1433:1433 -d mcr.microsoft.com/mssql/server:2022-latest
```

```
Server=localhost,1433;Database=TaskManagerDb;User Id=sa;Password=Your_password123;TrustServerCertificate=True
```

### 4. Run

```bash
dotnet run
```

In Development the database is created automatically. Open Swagger at `http://localhost:5224/swagger`.

To apply migrations manually instead:

```bash
dotnet ef database update
```

## API Endpoints

| Method | Route | Auth | Description |
|---|---|---|---|
| POST | `/api/auth/register` | No | Create an account |
| POST | `/api/auth/login` | No | Get access + refresh tokens |
| POST | `/api/auth/refresh` | No | Get new tokens from a refresh token |
| POST | `/api/auth/logout` | No | Revoke a refresh token |
| GET | `/api/tasks` | Yes | List your tasks (filter, search, sort, paginate) |
| GET | `/api/tasks/{id}` | Yes | Get one task |
| POST | `/api/tasks` | Yes | Create a task |
| PUT | `/api/tasks/{id}` | Yes | Update a task |
| DELETE | `/api/tasks/{id}` | Yes | Delete a task |

### List query parameters

`GET /api/tasks?status=Todo&priority=High&search=report&sortBy=dueDate&descending=true&page=1&pageSize=10`

| Parameter | Description |
|---|---|
| `status` | `Todo`, `InProgress`, `Done` |
| `priority` | `Low`, `Medium`, `High` |
| `search` | Text search in the task title / description |
| `sortBy` | `createdAt` (default), `dueDate`, `priority`, `title` |
| `descending` | `true` or `false` |
| `page`, `pageSize` | Pagination |

### Using the token

Send the access token in the header of protected requests:

```
Authorization: Bearer <access_token>
```

In Swagger, click **Authorize** and paste the token.

## Tests

```bash
dotnet test
```

## Security Notes

- Passwords are stored as hashes, never in plain text.
- Refresh tokens are stored as SHA-256 hashes and rotated on every refresh.
- Access tokens are short-lived (15 minutes by default, configurable under `Jwt`).
- Secrets are kept out of source control.

## Future Improvements

- Docker Compose for the API and database
- CI pipeline with GitHub Actions
- Role-based authorization
- Task categories and tags


