# NexaCart

[![Backend](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/backend.yml/badge.svg)](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/backend.yml)
[![Frontend](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/frontend.yml/badge.svg)](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/frontend.yml)

An online store for a single business in Egypt: a storefront for customers and a dashboard for the store's staff, in English and Arabic.

> **Status:** in development. The foundation and the sign-in API are ready. The rest of the accounts come next, then the catalog, inventory, cart, orders and payments.

| Part | Built with |
|---|---|
| API | .NET 10, ASP.NET Core, EF Core, ASP.NET Core Identity, FluentValidation, Serilog, Swagger |
| Database | SQL Server |
| Web | Angular 21, PrimeNG 21, SCSS |
| Tests | xUnit, Vitest |

## Getting started

You need:

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 24](https://nodejs.org)
- SQL Server. The default connection is `.\SQLEXPRESS` with Windows authentication. To use another server, change `ConnectionStrings:DefaultConnection` in `backend/src/NexaCart.API/appsettings.Development.json`.

### 1. Create the database

```powershell
cd backend
dotnet tool restore
dotnet ef database update -p src/NexaCart.Infrastructure -s src/NexaCart.API
```

### 2. Create a signing key

Access tokens are signed with a key that stays on your machine, outside the repository. From `backend`, once:

```powershell
dotnet user-secrets set "Jwt:Key" "$(New-Guid)$(New-Guid)" --project src/NexaCart.API
```

On a server, use the `Jwt__Key` environment variable instead.

### 3. Run the API

From `backend`:

```powershell
dotnet run --project src/NexaCart.API --launch-profile http
```

| Address | Purpose |
|---|---|
| <http://localhost:5100/swagger> | API documentation |
| <http://localhost:5100/health> | `Healthy` when the database is reachable |

### 4. Run the web application

In a second terminal, from `frontend/nexacart-web`:

```powershell
npm ci
npm start
```

| Address | Purpose |
|---|---|
| <http://localhost:4300> | Storefront |
| <http://localhost:4300/admin> | Store management |

The development server forwards `/api` to the API, so both use one address.

## Tests and builds

From `backend`:

```powershell
dotnet test --solution NexaCart.sln
dotnet build -c Release
```

The integration tests use a real SQL Server. They drop and rebuild a database named `NexaCartDb_Tests` on every run, and never touch `NexaCartDb`. To use another server, set the `NEXACART_TEST_CONNECTION` environment variable to a connection whose database name ends in `_Tests`.

From `frontend/nexacart-web`:

```powershell
npm test -- --watch=false
npm run lint
npm run format:check
npm run build
```

## Structure

```text
backend/
  src/
    NexaCart.Domain          Entities and business rules, without dependencies
    NexaCart.Application     Use cases, validation and contracts
    NexaCart.Infrastructure  Database, Identity and external services
    NexaCart.API             Endpoints, error handling and Swagger
  tests/
    NexaCart.UnitTests
    NexaCart.IntegrationTests
frontend/nexacart-web/src/app/
  core/                      API access, translations and theme
  layouts/                   Storefront and admin layouts
  features/                  Pages, loaded when they are opened
  shared/                    Components used by several features
```

## Signing in

| Endpoint (`/api/v1/auth`) | Purpose |
|---|---|
| `POST /register` | Creates a customer account |
| `POST /login` | Returns an access token that works for 15 minutes, and sets the refresh token cookie |
| `POST /refresh-token` | Exchanges the cookie for a new access token and a new cookie |
| `POST /logout` | Ends the session on this device |
| `GET /me` | Returns the signed-in user |

- The refresh token is in an `HttpOnly` cookie, so scripts can't read it, and only its hash is stored.
- Every refresh token works once. When an old one comes back, the session ends.
- Five wrong passwords lock the account for five minutes, and one address can send ten sign-in or register requests a minute.

## API responses

Successful answers have the same shape:

```json
{ "success": true, "message": "The API is running", "data": { "name": "NexaCart API", "version": "0.1.0" } }
```

Errors follow RFC 9457 (`application/problem+json`) and add a stable `code` that the web application translates, the invalid fields in `errors`, and a `traceId` that finds the request in the log:

```json
{
  "status": 400,
  "success": false,
  "code": "validation_failed",
  "message": "Validation failed",
  "errors": [{ "field": "fullName", "code": "not_empty", "message": "'Full Name' must not be empty." }],
  "traceId": "0HNR6NKRUJIPJ:00000001"
}
```
