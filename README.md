# E-Commerce API, storefront and admin dashboard

A REST API for an online store (.NET 8, ASP.NET Core, EF Core, JWT) and one React app (in `dashboard/`) with two sides: a customer storefront (browse with generated product images, reviews, wishlist, address book, cart with stock reservations, checkout, simulated payment) and an admin dashboard (products, orders, summary). What you see depends on the account's role.

**Live demo (simulated): https://hebasheikh.github.io/ecommerce-api/**

> The live demo is the real React app running on GitHub Pages against an in-browser mock of the API with demo data. It is simulated: there is no server, nothing is stored outside your own browser (localStorage), data may reset at any time ("Reset demo data" in the banner), no real payments happen and no emails are sent. Use the banner buttons to sign in as the demo customer or demo admin. The real ASP.NET Core API is not hosted anywhere (hosting it needs a server host, and the demo deliberately uses the no-card route); run it locally as described below.

![Storefront](docs/screenshots/storefront-shop.svg)

![Product details and reviews](docs/screenshots/storefront-product.svg)

![Cart with stock reservation countdown](docs/screenshots/storefront-cart.svg)

![Customer orders and simulated payment](docs/screenshots/storefront-orders.svg)

![Wishlist](docs/screenshots/storefront-wishlist.svg)

![Simulated email notifications](docs/screenshots/storefront-inbox.svg)

![Admin summary](docs/screenshots/admin-summary.svg)

## What is in here

| Part | What it does |
| --- | --- |
| `src/ECommerce.API` | ASP.NET Core Web API: controllers, JWT auth, error handling, Swagger |
| `src/ECommerce.Core` | Entities, DTOs, service interfaces |
| `src/ECommerce.Infrastructure` | EF Core DbContext, services, token service, seeder |
| `src/ECommerce.Migrations.Sqlite` | EF Core migrations for SQLite |
| `src/ECommerce.Migrations.SqlServer` | EF Core migrations for SQL Server (generated, see the note below) |
| `tests/ECommerce.Tests` | xUnit unit and integration tests |
| `dashboard` | React + TypeScript app (Vite): customer storefront and admin dashboard |

**API features**

- Register and log in; passwords hashed with ASP.NET Core Identity's `PasswordHasher`; JWT bearer tokens (15 minutes) with `Admin` and `Customer` roles.
- Refresh tokens: login and register also return a refresh token (7 days, stored only as a SHA-256 hash). `POST /api/auth/refresh` rotates it; reusing an already-rotated token is rejected and ends all of that user's sessions. `POST /api/auth/logout` revokes it.
- Rate limiting: `/api/auth/*` allows 10 requests per minute per client IP (`RateLimit:AuthPermitLimit`, `RateLimit:AuthWindowSeconds`); further requests get HTTP 429. The counters live behind a pluggable `IRateLimitStore` (fixed window). The default `Database` store keeps them in the application's database, so instances sharing one database coordinate the limit. Setting `RateLimit:Store` to `Redis` plus `RateLimit:RedisConnection` switches to the provided Redis store (INCR with key expiry) for instances with separate databases. The Redis store is unit-tested against a fake Redis client; it has not been run against a real Redis server here.
- Product images: `GET /api/products/{id}/image` returns a real, freely licensed photo for the seeded demo products (embedded in the repository; credits and licenses below) and a generated SVG illustration (gradient plus the product's initials) for any other product.
- Reviews: one review per user per product (`GET`/`PUT`/`DELETE /api/products/{id}/reviews`), with an average rating and a verified-purchase badge for users who bought the product.
- Wishlist: per-user saved products (`GET /api/wishlist`, `PUT`/`DELETE /api/wishlist/{productId}`).
- Address book: per-user saved addresses with a default flag (`/api/addresses`); checkout accepts either a saved address id or a free-text address.
- Stock reservations: adding an item to the cart holds its stock for 30 minutes (`CartItem.ReservedUntilUtc`), so another user cannot buy your reserved units; holds expire automatically and the cart shows the countdown. Checkout consumes the holds inside the same transaction.
- Notifications: registering, ordering, paying and order-status changes create notifications stored in the database (`GET /api/notifications`) and hand them to a pluggable email transport behind `IEmailSender`. The default `File` transport writes each message as an `.eml` file into a local outbox (`Email:OutboxPath`, default `email-outbox/`) so you can open it in a mail client - **nothing is sent anywhere**. Setting `Email:Transport` to `Smtp` sends through an SMTP server you configure yourself (`Email:Smtp:Host/Port/User/Password`, from environment variables or user secrets; there are no credentials in the repository). Point it at your own server or a capture tool such as Papercut/Mailpit, not at real people.
- Payments behind an `IPaymentProvider` interface. The only implementation is a **simulated provider that moves no money** (no payment account, no card network): token `tok_decline` is declined with HTTP 402, any other token succeeds. `POST /api/orders/{id}/pay` marks a pending order as Paid and stores the simulated reference. A real gateway would need its own implementation of the interface.
- Products: public listing with text search, category and price filters and paging; admin-only create, update and delete.
- Cart: per-user cart with stock checks.
- Orders: checkout creates the order, reduces stock and clears the cart inside one database transaction; users only see their own orders.
- Admin: list all orders, change order status (cancelling restores stock), and a summary (product count, order count, revenue excluding cancelled orders, low-stock count).

**Storefront (customers)**: create an account or sign in, search products with generated images, open product details and write reviews, keep a wishlist, save addresses, add to cart (with a live stock-reservation countdown), check out with a saved or new address, and pay with the simulated provider (a "declined card" button shows the 402 path). Simulated emails for these actions appear in the Inbox tab.

**Admin dashboard**: admin sign-in (with automatic refresh-token renewal), summary tiles, product list with add, edit and delete, order list with status changes.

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

### 2. The web app (storefront and dashboard)

```bash
cd dashboard
npm install
npm run dev
```

Open `http://localhost:5173`. Customers use "Create an account"; the admin signs in with the email and password you set. The dev server forwards `/api` calls to `http://localhost:5142`; set `API_TARGET` to use another address.

## Tests and CI

```bash
dotnet test                      # API: 25 tests
cd dashboard && npm test         # web app: 12 tests
```

The web app tests cover sign-in and sign-up, role-based screens, token refresh, the product and order screens, the cart (including the reservation countdown and saved-address checkout), reviews, the wishlist, the address book, notifications, and the simulated payment. The API tests cover auth, product search and paging, cart and checkout rules, stock restore on cancellation, stock reservations (holds, expiry, checkout consumption), order ownership, role protection over HTTP, applying the SQLite migrations, a check that the migrations match the current model, refresh token rotation, reuse and logout, rate limiting (HTTP 429), reviews (one per user, verified purchase), the wishlist, the address book, notifications, and the simulated payment flow (success, decline, double payment, other users' orders). The integration tests use throw-away fixture credentials that exist only inside the test code. GitHub Actions (`.github/workflows/ci.yml`) builds and tests the API and lints, tests and builds the dashboard on every push and pull request.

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
| POST | `/api/auth/register`, `/api/auth/login`, `/api/auth/refresh`, `/api/auth/logout` | Public (rate limited) |
| GET | `/api/products`, `/api/products/{id}` | Public |
| POST, PUT, DELETE | `/api/products`, `/api/products/{id}` | Admin |
| GET | `/api/cart` | Customer |
| POST | `/api/cart/items` | Customer |
| PUT, DELETE | `/api/cart/items/{productId}` | Customer |
| POST | `/api/orders/checkout` | Customer (free-text or saved address) |
| GET | `/api/products/{id}/image` | Public (generated SVG) |
| GET, PUT, DELETE | `/api/products/{id}/reviews` | GET public; PUT/DELETE customer (own review) |
| GET | `/api/wishlist` | Customer |
| PUT, DELETE | `/api/wishlist/{productId}` | Customer |
| GET, POST | `/api/addresses` | Customer |
| PUT, DELETE | `/api/addresses/{id}` | Customer (own addresses) |
| GET | `/api/notifications` | Customer (own simulated emails) |
| GET | `/api/orders`, `/api/orders/{id}` | Customer (own orders) |
| POST | `/api/orders/{id}/pay` | Customer (own orders, simulated provider) |
| GET | `/api/admin/summary`, `/api/admin/orders` | Admin |
| PUT | `/api/admin/orders/{id}/status` | Admin |

## Image credits

The seeded demo products show freely licensed photos from Wikimedia Commons, embedded in `src/ECommerce.API/Controllers/ProductPhotos.cs`:

- "Wireless Mouse": [A black wireless computer mouse](https://commons.wikimedia.org/wiki/File:A_black_wireless_computer_mouse.jpg) by Pixloom, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Mechanical Keyboard": [Beautiful Mechanical Keyboard](https://commons.wikimedia.org/wiki/File:Beautiful_Mechanical_Keyboard.jpg) by Anirban Saha, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "27-inch Monitor": [ASUS PB278Q](https://commons.wikimedia.org/wiki/File:ASUS_PB278Q_(PXL_20250914_223256075).jpg) by Hayden Schiff, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- "USB-C Hub": [USB-C Digital AV Multiport Adapter](https://commons.wikimedia.org/wiki/File:USB-C_Digital_AV_Multiport_Adapter.jpeg) by Thefreeencyclopedia1, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).

Any product you add yourself gets a generated SVG illustration instead.

## Not done

- Real payment processing: only the simulated provider exists. No money moves anywhere.
- Emails are not delivered to real inboxes: the default transport writes .eml files, and the SMTP transport is for your own server or a capture tool.
- The Redis rate-limit store is provided and unit-tested but not verified against a running Redis server.
- SQL Server has not been run against a real server (see above): its migrations are generated but unverified.
- Deployment: only the front end is deployed, as the simulated GitHub Pages demo above (in-browser mock API, demo data). The real ASP.NET Core API is not deployed and runs locally only. The mock in `dashboard/src/demo/` mirrors the API routes but is not the API, so the demo does not prove server behaviour; the .NET tests do.
