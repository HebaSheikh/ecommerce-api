# E-Commerce API

A REST API for an online store, built with .NET 8, ASP.NET Core, Entity Framework Core and JWT authentication.

This repository contains the **backend only**. There is no frontend or admin dashboard in it yet.

## What it does

- **Auth**: register and log in; passwords are hashed with ASP.NET Core Identity's `PasswordHasher`; JWT bearer tokens with `Admin` and `Customer` roles.
- **Products**: public listing with text search, category and price filters and paging; admin-only create, update and delete.
- **Cart**: per-user cart with stock checks when adding or changing quantities.
- **Orders**: checkout turns the cart into an order inside a database transaction, reduces stock and clears the cart; users see only their own orders.
- **Admin**: list all orders, change order status (cancelling restores stock), and a summary (product count, order count, revenue excluding cancelled orders, low-stock count).
- **Swagger UI** in Development at `/swagger`.

## Structure

```
src/
  ECommerce.Core/            Entities, DTOs, service interfaces
  ECommerce.Infrastructure/  EF Core DbContext, services, JWT token service, demo-data seeder
  ECommerce.API/             Controllers, error-handling middleware, startup
tests/
  ECommerce.Tests/           xUnit unit tests and API integration tests
```

## Run it

Requires the .NET 8 SDK.

```bash
dotnet run --project src/ECommerce.API
```

In Development this uses a local SQLite file (`ecommerce.db`), creates the schema, and seeds four demo products and an admin user (`admin@example.com` / `Admin#12345`). Those credentials and the signing key in `appsettings.Development.json` are for local development only.

Open `http://localhost:5142/swagger` (check the console for the actual port), log in through `POST /api/auth/login`, and paste the token into the Authorize button.

Outside Development you must supply `Jwt__Key` (a secret of at least 32 characters) yourself, and seeding is off unless you set `Seed__Enabled=true` and `Seed__AdminPassword`.

### Using SQL Server

Set `Database:Provider` to `SqlServer` and `ConnectionStrings:Default` to your connection string. The SQL Server provider is wired in but has **not been tested** here; everything was run against SQLite.

## Tests

```bash
dotnet test
```

16 tests: unit tests for auth, products, cart and order rules (in-memory SQLite) and integration tests that boot the API and exercise register, login, role protection, shopping and checkout over HTTP.

## Endpoints

| Method | Route | Access |
| --- | --- | --- |
| POST | `/api/auth/register`, `/api/auth/login` | Public |
| GET | `/api/products`, `/api/products/{id}` | Public |
| POST, PUT, DELETE | `/api/products`, `/api/products/{id}` | Admin |
| GET | `/api/cart` | Customer |
| POST | `/api/cart/items` | Customer |
| PUT, DELETE | `/api/cart/items/{productId}` | Customer |
| POST | `/api/orders/checkout` | Customer |
| GET | `/api/orders`, `/api/orders/{id}` | Customer (own orders) |
| GET | `/api/admin/summary`, `/api/admin/orders` | Admin |
| PUT | `/api/admin/orders/{id}/status` | Admin |

## Not done yet

- React admin dashboard.
- EF Core migrations (the schema is created with `EnsureCreated`, fine for a demo, not for upgrades).
- Payment processing: checkout creates an order with status `Pending`; no payment provider is connected.
- Refresh tokens, rate limiting, CI pipeline.
- Deployment: this has not been deployed anywhere.
