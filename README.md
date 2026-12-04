# E-Commerce API and admin dashboard

A REST API for an online store (.NET 8, ASP.NET Core, EF Core, JWT) and a React admin dashboard for managing products and orders.

![Dashboard summary](docs/screenshots/dashboard-summary.png)

## What is in here

| Part | What it does |
| --- | --- |
| `src/ECommerce.API` | ASP.NET Core Web API: controllers, JWT auth, error handling, Swagger |
| `src/ECommerce.Core` | Entities, DTOs, service interfaces |
| `src/ECommerce.Infrastructure` | EF Core DbContext, services, token service, seeder |
| `src/ECommerce.Migrations.Sqlite` | EF Core migrations for SQLite |
| `src/ECommerce.Migrations.SqlServer` | EF Core migrations for SQL Server (generated, see the note below) |
| `tests/ECommerce.Tests` | xUnit unit and integration tests |
| `dashboard` | React + TypeScript admin dashboard (Vite) |

**API features**

- Register and log in; passwords hashed with ASP.NET Core Identity's `PasswordHasher`; JWT bearer tokens with `Admin` and `Customer` roles.
- Products: public listing with text search, category and price filters and paging; admin-only create, update and delete.
- Cart: per-user cart with stock checks.
- Orders: checkout creates the order, reduces stock and clears the cart inside one database transaction; users only see their own orders.
- Admin: list all orders, change order status (cancelling restores stock), and a summary (product count, order count, revenue excluding cancelled orders, low-stock count).

**Dashboard features**: admin sign-in, summary tiles, product list with add, edit and delete, order list with status changes.

## Run it locally

You need the .NET 8 SDK and Node.js 20 or newer.

### 1. The API

Secrets are never stored in the repository. Set them once with user secrets (the key must be at least 32 characters; the admin password is your choice):

```bash
cd src/ECommerce.API
dotnet user-secrets set "Jwt:Key" "<a long random string, 32+ characters>"
dotnet user-secrets set "Seed:AdminEmail" "you@example.com"
dotnet user-secrets set "Seed:AdminPassword" "<a strong password>"
dotnet run --launch-profile http
```

In Development the app applies the EF Core migrations to a local SQLite file (`ecommerce.db`), adds four demo products when the catalogue is empty, and creates the admin account from the secrets above. Swagger is at `http://localhost:5142/swagger`.

Environment variables work as well (`Jwt__Key`, `Seed__AdminEmail`, `Seed__AdminPassword`). Without `Jwt:Key` the API refuses to start. Outside Development, set `Database__Migrate=true` to apply migrations at startup, and `Seed__Enabled=true` if you want the demo products and first admin.

### 2. The dashboard

```bash
cd dashboard
npm install
npm run dev
```

Open `http://localhost:5173` and sign in with the admin email and password you set. The dev server forwards `/api` calls to `http://localhost:5142`; set `API_TARGET` to use another address.

| Products | Orders |
| --- | --- |
| ![Products](docs/screenshots/dashboard-products.png) | ![Orders](docs/screenshots/dashboard-orders.png) |

## Tests and CI

```bash
dotnet test                      # API: 19 tests
cd dashboard && npm test         # dashboard: 8 tests
```

The API tests cover auth, product search and paging, cart and checkout rules, stock restore on cancellation, order ownership, role protection over HTTP, applying the SQLite migrations, and a check that the migrations match the current model. The integration tests use throw-away fixture credentials that exist only inside the test code. GitHub Actions (`.github/workflows/ci.yml`) builds and tests the API and lints, tests and builds the dashboard on every push and pull request.

## Database notes

- SQLite is the default and is what the tests and manual runs use.
- To use SQL Server, set `Database:Provider` to `SqlServer` and `ConnectionStrings:Default` to your connection string, and set `Database:Migrate` to `true`. **The SQL Server migrations were generated with `dotnet ef` but have not been run against a real SQL Server**, because none was available. Treat that path as untested.
- After changing an entity, add a migration for each provider:

```bash
dotnet ef migrations add <Name> --project src/ECommerce.Migrations.Sqlite --startup-project src/ECommerce.Migrations.Sqlite   
dotnet ef migrations add <Name> --project src/ECommerce.Migrations.SqlServer --startup-project src/ECommerce.Migrations.SqlServer
```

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

## Not done

- Payment processing: checkout creates an order with status `Pending`; no payment provider is connected.
- A customer-facing storefront (the dashboard is admin only).
- Refresh tokens and rate limiting.
- Deployment: this project is not deployed anywhere and runs locally only.
