# E-Commerce API, storefront and admin dashboard

**A REST API for an online store, with the React storefront and admin dashboard that use it.** .NET 8, ASP.NET Core, EF Core and JWT on one side; TypeScript and React on the other.

[![Live demo](https://img.shields.io/badge/live_demo-hebasheikh.github.io%2Fecommerce--api-0090ff?style=flat-square&logo=githubpages&logoColor=white)](https://hebasheikh.github.io/ecommerce-api/) [![CI](https://github.com/HebaSheikh/ecommerce-api/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/HebaSheikh/ecommerce-api/actions/workflows/ci.yml) [![Deploy demo](https://github.com/HebaSheikh/ecommerce-api/actions/workflows/pages.yml/badge.svg?branch=main)](https://github.com/HebaSheikh/ecommerce-api/actions/workflows/pages.yml)
![.NET 8](https://img.shields.io/badge/.NET-8-512BD4?style=flat-square&logo=dotnet&logoColor=white) ![C#](https://img.shields.io/badge/C%23-239120?style=flat-square&logo=csharp&logoColor=white) ![React](https://img.shields.io/badge/React-18-61DAFB?style=flat-square&logo=react&logoColor=white) ![TypeScript](https://img.shields.io/badge/TypeScript-3178C6?style=flat-square&logo=typescript&logoColor=white)

[![The storefront home page](docs/screenshots/storefront-home.png)](https://hebasheikh.github.io/ecommerce-api/)

[![The catalogue with filters, sort and pagination](docs/screenshots/storefront-catalog.png)](https://hebasheikh.github.io/ecommerce-api/)

> The live demo is the real React app on GitHub Pages against an in-browser mock of the API: no server, nothing stored outside your own browser, data may reset, no real payments and no emails. The banner buttons sign you in as the demo customer or the demo admin. The ASP.NET Core API is not hosted anywhere; run it locally as described below.

The demo opens in the dark theme that matches the portfolio site; the **Light mode** button in the header switches it, and the choice is remembered in the browser.

## Data in this repository is fictional

The shop is invented. Every product, price, customer, address, order, payment and review in the seeded database and in the demo is made up for this project: no real shop, stock or sale is behind it, no money moves, and nothing here comes from an employer, a client or a real customer. The product photos are public Wikimedia Commons images, credited under [Image credits](#image-credits), not pictures of stock this shop holds. The shipping rule, the coupon codes and the tax figures are this project's own placeholders rather than a shop's real policy. This repository is a personal portfolio project, not a store.

## Both halves, in one repo

- **UI — `dashboard/`**: React + TypeScript (Vite): the customer storefront (home, catalogue, product, cart, three-step checkout, orders, wishlist, addresses, inbox) and the admin dashboard (products, orders, summary with charts). The two screenshots at the top of this file are captures of it.
- **API — `src/ECommerce.API`**: ASP.NET Core controllers: auth with JWT and refresh tokens, products and product images, cart, orders, payments, reviews, admin. Swagger in development.
- **Data — `src/ECommerce.Core`, `src/ECommerce.Infrastructure`**: EF Core entities and DbContext: User, Product, CartItem, Order, OrderItem, PaymentIntent, PaymentAttempt, PaymentRefund, Review, WishlistItem, Address, RefreshToken, Notification, RateLimitCounter, with migrations for SQLite and SQL Server.
- **Tests — `tests/ECommerce.Tests`**: xUnit unit and integration tests over the services and the endpoints.

The demo is the real React UI on an in-browser mock of the API, because GitHub Pages cannot host ASP.NET Core. The API itself is real and runs locally with `dotnet run --project src/ECommerce.API`; it is not hosted anywhere.

## What is in here

| Part | What it does |
| --- | --- |
| `src/ECommerce.API` | ASP.NET Core Web API: controllers, JWT auth, error handling, Swagger |
| `src/ECommerce.Core` | Entities, DTOs, service interfaces |
| `src/ECommerce.Infrastructure` | EF Core DbContext, services, token service, seeder |
| `src/ECommerce.Migrations.Sqlite` | EF Core migrations for SQLite |
| `src/ECommerce.Migrations.SqlServer` | EF Core migrations for SQL Server (checked, see the note below) |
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
- Payments as a lifecycle, not a single call. Creating a payment fixes the amount from the order (a client cannot send its own amount), and an intent moves `RequiresPayment` → `Processing` → `Succeeded` or `Failed`. A failed attempt leaves the order pending and records why, so the customer can retry; a succeeded intent cannot be charged again.
  - `IPaymentGateway` has two implementations. `SandboxPaymentGateway` is the default (`Payments:Provider` = `Sandbox`): it **moves no money** and has no payment account, and its tokens `tok_decline`, `tok_insufficient_funds` and `tok_3ds_required` produce a decline, an insufficient-funds failure and an authentication-required failure, while any other token succeeds. `StripePaymentGateway` talks to Stripe's REST API directly (create and confirm a PaymentIntent, create a refund) and verifies Stripe's webhook signature. It needs `Payments:Stripe:SecretKey` and `Payments:Stripe:WebhookSecret` (user secrets or environment variables; there are none in the repository), and **without a secret key it refuses to charge and answers HTTP 503** rather than pretending.
  - Every attempt is stored: card brand and last four digits, error code and message, and the idempotency key used. Refunds are separate records and can be partial, but never add up to more than was captured; a refund against a payment that has not succeeded is refused with HTTP 409.
  - Idempotency: send `Idempotency-Key` on `POST /api/payments/intents` and the same request returns the stored answer, including a stored decline, instead of charging twice. The same key with a different body is refused with HTTP 409. Keys are scoped to the user and expire after 24 hours.
  - Webhooks: `POST /api/webhooks/payments/{provider}` verifies the `Stripe-Signature` (or `X-Webhook-Signature`) timestamped HMAC, refuses a signature older than five minutes, and ignores an event id it has already processed, so a retried delivery does not apply twice.
  - `POST /api/orders/{id}/pay` still exists and now runs through the same service, so the storefront keeps working.
- Products: public listing with text search, category, price and minimum-rating filters, sorting (name, price, rating, newest) and paging; `GET /api/products/categories` lists categories with counts; admin-only create, update and delete.
- Cart: per-user cart with stock checks. `POST /api/cart/quote` previews a coupon discount.
- Coupons: code-defined demo codes (no database change): `WELCOME10` (10% off), `TECH15` (15% off orders of $50 or more), `SAVE20` ($20 off orders of $100 or more). Checkout accepts `couponCode`; orders store subtotal, discount and total.
- Order tracking: orders return a `timeline` (placed, payment received, shipped, delivered, or cancelled) derived from the order status. Only "Order placed" has a timestamp; the later steps show reached or not reached, because status changes are not timestamped.
- Orders: checkout creates the order, reduces stock and clears the cart inside one database transaction; users only see their own orders.
- Admin: list all orders, change order status (cancelling restores stock), and a summary (product count, order count, revenue excluding cancelled orders, low-stock count) and `GET /api/admin/analytics` (revenue by day, orders by status, top products, sales by category).

**Storefront (customers)**: create an account or sign in, search products with generated images, open product details and write reviews, keep a wishlist, save addresses, add to cart (with a live stock-reservation countdown), check out with a saved or new address, and pay (a "declined card" button shows the 402 path). Simulated emails for these actions appear in the Inbox tab.

**Admin dashboard**: admin sign-in (with automatic refresh-token renewal), summary tiles with SVG charts (revenue by day, orders by status, top products, sales by category), product list with add, edit and delete, order list with status changes.

**Demo versus API**: the live demo and the seeded API share the same screens, but the demo catalogue is richer. The mock API seeds 16 products in 6 categories with up to three photos each (gallery). The real API also seeds 16 products in 6 categories, but only the original 4 have real photos; the others show the generated SVG, and the API has no multi-image gallery. Order dates in the demo are generated demo data, and the demo cart hold is 15 minutes (the API holds stock for 30). The demo's mock API still pays through the older single simulated call; the intent, refund and webhook routes exist only in the real API, so the demo shows the screen, not the server-side payment logic.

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
dotnet test                      # API: 74 tests
cd dashboard && npm test         # web app: 12 tests
```

The web app tests cover sign-in and sign-up, role-based screens, token refresh, the product and order screens, the cart (including the reservation countdown and saved-address checkout), reviews, the wishlist, the address book, notifications, and the simulated payment. The API tests cover auth, product search and paging, cart and checkout rules, stock restore on cancellation, stock reservations (holds, expiry, checkout consumption), order ownership, role protection over HTTP, applying the SQLite migrations, a check that the migrations match the current model, refresh token rotation, reuse and logout, rate limiting (HTTP 429), reviews (one per user, verified purchase), the wishlist, the address book, notifications, and payment: intent creation and reuse, a decline leaving the order pending with the attempt recorded, a second confirm not charging twice, another user's intent refused, partial and over-refunds, idempotent replay and key reuse with a different body, webhook signature good, bad, stale and replayed, the Stripe request shape (URL, bearer key, idempotency header, form fields, minor units) against a stubbed HTTP handler, the payment routes over real HTTP, and the SQL Server migrations matching the model and producing T-SQL for every table. The integration tests use throw-away fixture credentials that exist only inside the test code. GitHub Actions (`.github/workflows/ci.yml`) builds and tests the API and lints, tests and builds the dashboard on every push and pull request.

## Database notes

- SQLite is the default and is what the tests and manual runs use.
- To use SQL Server, set `Database:Provider` to `SqlServer` and `ConnectionStrings:Default` to your connection string, and set `Database:Migrate` to `true`. **The SQL Server migrations are checked, but not run against a real SQL Server.** Two tests assert that the SQL Server migrations match the current model (no pending changes) and that `dotnet ef migrations script` produces T-SQL covering every table and the payment tables in particular. No SQL Server was available here, so the migrations have never been applied to a real database: treat actually running that path as unverified.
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
| POST | `/api/orders/{id}/pay` | Customer (own orders; runs through the payment service) |
| POST | `/api/payments/intents` | Customer (`Idempotency-Key` supported) |
| POST | `/api/payments/intents/{id}/confirm` | Customer (own intents) |
| GET | `/api/payments/intents/{id}` | Customer (own intents) |
| POST | `/api/payments/intents/{id}/refunds` | Customer (own intents, up to the captured amount) |
| POST | `/api/webhooks/payments/{provider}` | Public (signature verified) |
| GET | `/api/products/categories` | Public |
| POST | `/api/cart/quote` | Customer (coupon preview) |
| GET | `/api/admin/summary`, `/api/admin/analytics`, `/api/admin/orders` | Admin |
| PUT | `/api/admin/orders/{id}/status` | Admin |

## Image credits

The seeded demo products show freely licensed photos from Wikimedia Commons, embedded in `src/ECommerce.API/Controllers/ProductPhotos.cs`:

- "Wireless Mouse": [A black wireless computer mouse](https://commons.wikimedia.org/wiki/File:A_black_wireless_computer_mouse.jpg) by Pixloom, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Mechanical Keyboard": [Beautiful Mechanical Keyboard](https://commons.wikimedia.org/wiki/File:Beautiful_Mechanical_Keyboard.jpg) by Anirban Saha, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "27-inch Monitor": [ASUS PB278Q](https://commons.wikimedia.org/wiki/File:ASUS_PB278Q_(PXL_20250914_223256075).jpg) by Hayden Schiff, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- "USB-C Hub": [USB-C Digital AV Multiport Adapter](https://commons.wikimedia.org/wiki/File:USB-C_Digital_AV_Multiport_Adapter.jpeg) by Thefreeencyclopedia1, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).

The extra demo products (and the extra gallery photos) used by the live demo only, embedded in `dashboard/src/demo/photos*.ts`:

- "Foldable Laptop Stand": [Laptop stand](https://commons.wikimedia.org/wiki/File:Laptop_stand.jpg) by Solijon Solayev, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Foldable Laptop Stand": [Trust Notebook Cooling Stand Xtreme](https://commons.wikimedia.org/wiki/File:Trust_Notebook_Cooling_Stand_Xtreme.jpg) by Air fans, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "HD Webcam": [Webcam 01](https://commons.wikimedia.org/wiki/File:Webcam_01.jpg) by Pmwiki1, [CC0](https://creativecommons.org/publicdomain/zero/1.0/).
- "HD Webcam": [Webcam (Logitech c922)](https://commons.wikimedia.org/wiki/File:Webcam_(Logitech_c922).jpg) by Zsinytwiki, [CC0](https://creativecommons.org/publicdomain/zero/1.0/).
- "HD Webcam": [Webcam on computer screen](https://commons.wikimedia.org/wiki/File:Webcam_on_computer_screen.jpg) by Peterhcharlton, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- "Wireless Headphones": [Sony WH-CH510 Bluetooth Over-Ear Headphone](https://commons.wikimedia.org/wiki/File:Sony_WH-CH510_Bluetooth_Over-Ear_Headphone.jpg) by RPSkokie, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Studio Headphones": [Bose QuietComfort 25 Acoustic Noise Cancelling Headphones with Carry Case](https://commons.wikimedia.org/wiki/File:Bose_QuietComfort_25_Acoustic_Noise_Cancelling_Headphones_with_Carry_Case.jpg) by Florian Fuchs, CC BY-SA 3.0.
- "Studio Headphones": [Headphones 1](https://commons.wikimedia.org/wiki/File:Headphones_1.jpg) by No machine-readable author provided. PJ assumed (based on co, CC BY-SA 3.0.
- "Bluetooth Speaker": [JBL Flip 3 bluetooth speaker (DSCF2653)](https://commons.wikimedia.org/wiki/File:JBL_Flip_3_bluetooth_speaker_(DSCF2653).jpg) by Trougnouf, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- "Bluetooth Speaker": [JBL CHARGE3 という Portable Bluetooth Speaker 、疲れない音ですね。車載するよ！ (28494681635)](https://commons.wikimedia.org/wiki/File:JBL_CHARGE3_%E3%81%A8%E3%81%84%E3%81%86_Portable_Bluetooth_Speaker_%E3%80%81%E7%96%B2%E3%82%8C%E3%81%AA%E3%81%84%E9%9F%B3%E3%81%A7%E3%81%99%E3%81%AD%E3%80%82%E8%BB%8A%E8%BC%89%E3%81%99%E3%82%8B%E3%82%88%EF%BC%81_(28494681635).jpg) by Masahiko OHKUBO from Kobe, Japan, CC BY 2.0.
- "Bluetooth Speaker": [JBL GO2 Bluetooth speaker with ports covered under hatch](https://commons.wikimedia.org/wiki/File:JBL_GO2_Bluetooth_speaker_with_ports_covered_under_hatch.jpg) by Pittigrilli, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Wireless Earbuds": [ActiveSound wireless earbuds by Hykker (POJM200483)](https://commons.wikimedia.org/wiki/File:ActiveSound_wireless_earbuds_by_Hykker_(POJM200483).jpg) by Warszawska róg Szerokiej w Tomaszowie Mazowieckim, w wojewód, Public domain.
- "Wireless Earbuds": [Yamaha TW-E3A Earbuds Customize, Japan; April 2021 (01)](https://commons.wikimedia.org/wiki/File:Yamaha_TW-E3A_Earbuds_Customize,_Japan;_April_2021_(01).jpg) by MIKI Yoshihito. (#mikiyoshihito), CC BY 2.0.
- "USB Microphone": [Rode NT-USB-Mikrofon](https://commons.wikimedia.org/wiki/File:Rode_NT-USB-Mikrofon.JPG) by Max Lankau, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "USB Microphone": [Rode NT-USB Mikrofon](https://commons.wikimedia.org/wiki/File:Rode_NT-USB_Mikrofon.jpg) by Martin Rulsch for Wikimedia Deutschland, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "USB Microphone": [Rode NT-USB](https://commons.wikimedia.org/wiki/File:Rode_NT-USB.jpg) by Nicolas Rück (WMDE), CC BY-SA 3.0.
- "Desk Lamp": [A desk lamp](https://commons.wikimedia.org/wiki/File:A_desk_lamp.jpg) by AirbusA330772673, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Office Chair": [Buerostuhl (fcm)](https://commons.wikimedia.org/wiki/File:Buerostuhl_(fcm).jpg) by Photograph:  Frank C. Müller, Baden-Baden, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Game Controller": [Gravis Destroyer PC gamepad c 2000](https://commons.wikimedia.org/wiki/File:Gravis_Destroyer_PC_gamepad_c_2000.jpg) by Multicherry, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Game Controller": [Gravis Destroyer PC gamepad (iv) (rear)](https://commons.wikimedia.org/wiki/File:Gravis_Destroyer_PC_gamepad_(iv)_(rear).jpg) by Multicherry, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Game Controller": [M-tech Gamepad Joystick (52711424910)](https://commons.wikimedia.org/wiki/File:M-tech_Gamepad_Joystick_(52711424910).jpg) by Reza Almanda from Bogor, Indonesia, CC BY 2.0.
- "Smartwatch": [PineTime smartwatch](https://commons.wikimedia.org/wiki/File:PineTime_smartwatch.jpg) by Unnerving duck, [CC0](https://creativecommons.org/publicdomain/zero/1.0/).
- "Smartwatch": [Huawei Smartwatch Fit 2 (1)](https://commons.wikimedia.org/wiki/File:Huawei_Smartwatch_Fit_2_(1).jpg) by D Eaketts, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Smartwatch": [Huawei Smartwatch Fit 2](https://commons.wikimedia.org/wiki/File:Huawei_Smartwatch_Fit_2.jpg) by D Eaketts, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).
- "Fitness Band": [Huawei Smartwatch (Band 4)](https://commons.wikimedia.org/wiki/File:Huawei_Smartwatch_(Band_4).jpg) by TheArchivistMan, [CC0](https://creativecommons.org/publicdomain/zero/1.0/).

Any product you add yourself gets a generated SVG illustration instead.

## Not done

- No live payment provider was exercised. The payment lifecycle, refunds, idempotency and webhooks are implemented and tested, but the sandbox gateway is what the tests use and the Stripe gateway is only tested against a stubbed HTTP handler: no Stripe account was used, no request reached Stripe, and no money moved anywhere.
- Emails are not delivered to real inboxes: the default transport writes .eml files, and the SMTP transport is for your own server or a capture tool.
- The Redis rate-limit store is provided and unit-tested but not verified against a running Redis server.
- SQL Server has not been run against a real server (see above): the migrations match the model and produce T-SQL for every table, but they have never been applied to a database.
- Deployment: only the front end is deployed, as the simulated GitHub Pages demo above (in-browser mock API, demo data). The real ASP.NET Core API is not deployed and runs locally only. The mock in `dashboard/src/demo/` mirrors the API routes but is not the API, so the demo does not prove server behaviour; the .NET tests do.

## License

See [LICENSE](LICENSE).
