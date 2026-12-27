# HaritaGhar-Backend

\# HaritaGhar Backend



HaritaGhar is an agriculture, gardening, land management, equipment rental, and workforce marketplace platform.



\## Tech Stack



\- ASP.NET Core 10 (.NET 10 LTS)

\- Entity Framework Core

\- PostgreSQL

\- Clean Architecture

\- CQRS + MediatR

\- JWT Authentication



\## Project Structure



src/

├── HaritaGhar.API

├── HaritaGhar.Application

├── HaritaGhar.Domain

├── HaritaGhar.Infrastructure

└── HaritaGhar.Contracts



\## Features



\- Plant Marketplace

\- Plant Knowledge Base

\- AMC Management

\- Equipment Rental

\- Agricultural Workforce Marketplace

\- Land Management



\## Status



🚧 Under Active Development



## Configuration and secrets

`appsettings.json` only holds non-sensitive defaults. The database password, JWT signing key, Razorpay keys and WhatsApp token must never be committed; leave them empty in the file and supply them from one of the sources below. ASP.NET Core reads them in this order, later sources winning: `appsettings.json`, `appsettings.{Environment}.json`, user secrets (Development only), environment variables.

### Local development: user secrets

Run these once from the repository root. Values are stored outside the repo in your user profile.

```bash
cd src/HaritaGhar.API
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=haritaghar;Username=haritaghar;Password=<your-local-password>"
dotnet user-secrets set "JwtSettings:Secret" "<random string, at least 32 characters>"
dotnet user-secrets set "Otp:Pepper" "<random string, at least 32 characters>"
dotnet user-secrets set "InitialAdmin:Email" "<your admin email>"
dotnet user-secrets set "InitialAdmin:Password" "<at least 12 characters>"
dotnet user-secrets set "Razorpay:KeyId" "<test key id>"
dotnet user-secrets set "Razorpay:KeySecret" "<test key secret>"
dotnet user-secrets set "WhatsApp:ApiToken" "<token>"
dotnet user-secrets set "WhatsApp:PhoneNumberId" "<phone number id>"
dotnet user-secrets set "WhatsApp:OwnerPhone" "<owner phone>"
```

### Servers, containers and CI: environment variables

Use a double underscore in place of the colon. See `.env.example` for the full list.

```bash
ConnectionStrings__DefaultConnection="Host=...;Password=..."
JwtSettings__Secret="..."
```

## Build requirements

- .NET SDK 10.0.100 or later (pinned in `global.json`)
- The target framework is set once in `Directory.Build.props`, and every NuGet version is set once in `Directory.Packages.props` (Central Package Management). Add new packages there and reference them in a csproj without a `Version` attribute.

## Database

PostgreSQL is accessed through EF Core (Npgsql) in `HaritaGhar.Infrastructure`. Tables and columns use snake_case, and migrations live in `src/HaritaGhar.Infrastructure/Persistence/Migrations`. The API refuses to start if `ConnectionStrings:DefaultConnection` is missing, so set it with user secrets or an environment variable first (see above).

Restore the local EF tool once, then apply migrations:

```bash
dotnet tool restore
dotnet ef database update --project src/HaritaGhar.Infrastructure --startup-project src/HaritaGhar.API
```

Add a migration after changing the model:

```bash
dotnet ef migrations add <Name> --project src/HaritaGhar.Infrastructure --startup-project src/HaritaGhar.API --output-dir Persistence/Migrations
```

`GET /health` reports `Unhealthy` (503) when the database is unreachable.

Domain events raised by entities are written to the `outbox_messages` table in the same transaction as the change that produced them. Publishing those rows to the message bus will be added with MassTransit.

## Running with Docker Compose

```bash
cp .env.example .env   # then fill in POSTGRES_PASSWORD, JwtSettings__Secret, Otp__Pepper and InitialAdmin__*
docker compose up --build
```

The API listens on `http://localhost:8080`. With `Database__ApplyMigrationsOnStartup=true` it migrates the database on start and creates the first SuperAdmin from `InitialAdmin__*` if no admin exists yet.

## Architecture

A modular monolith in four layers. Each module (Users, Customers, Partners, Locations, Taxes, Marketplace, and later rentals and contracts) has its own folder in every layer and its own PostgreSQL schema.

- **Domain**: aggregates, value objects (`PhoneNumber`, `Email`, `Money` in paise, `GeoCoordinate` with six decimal places), domain events and `Result`/`Error`. Business rules live on the aggregates and take the current time as a parameter so they are deterministic in tests.
- **Application**: one MediatR command or query per use case, a FluentValidation validator for each, and handlers that return `Result`. A pipeline validates every request and logs its outcome and duration.
- **Infrastructure**: EF Core mappings, repositories, read-side queries, JWT, BCrypt, the WhatsApp OTP sender and the outbox interceptor.
- **API**: thin controllers that map `Contracts` request bodies to commands and `Result` errors to problem+json responses. Routes are versioned under `/api/v1` so they can be mapped one to one in the Ocelot gateway later.

The building blocks, the auth flow and the customer and partner models were ported from the ZigoNow codebase and adapted: one database instead of one per service, the transactional outbox instead of publishing after commit, and HaritaGhar-specific partner capabilities instead of vehicles and dispatch clusters.

## Authentication

Customers and partners sign in with a phone number and a one time code. Admins sign in with email and password.

| Endpoint | Purpose |
|---|---|
| `POST /api/v1/auth/otp/send` | Send a 6 digit code by WhatsApp (default) or SMS. Limited to 3 codes per number per 10 minutes and 10 requests per IP per minute. |
| `POST /api/v1/auth/otp/verify` | Verify the code. Creates the account on first sign in with the requested role (Customer or Partner) and returns an access token (15 minutes) and a refresh token. |
| `POST /api/v1/auth/refresh` | Rotate the refresh token. Reusing an old refresh token signs the user out everywhere. |
| `POST /api/v1/auth/admin/login` | Admin email and password sign in. |
| `POST /api/v1/auth/logout` | Sign out this device, or every device with `allDevices: true`. |
| `GET /api/v1/auth/me` | Current account and its devices. |

OTP codes are stored only as an HMAC with `Otp:Pepper`, never in plain text and never in the outbox. The requested channel is tried first and the other configured channel second, so a WhatsApp outage falls back to SMS (StartMessaging, settings under `Sms:StartMessaging`) and the other way round. In Development, if neither is configured, the code is written to the API log so the apps can be built without provider accounts. Outside Development a missing provider fails the request.

WhatsApp delivery needs an approved **authentication** template whose name is set in `WhatsApp:OtpTemplateName` (default `haritaghar_otp`), with a copy-code button.

## Modules in this release

| Area | Endpoints |
|---|---|
| Customers | `POST/GET/PUT /api/v1/customers/me`, address add, update, delete and set default under `/api/v1/customers/me/addresses` |
| Partners | `POST/GET/PUT /api/v1/partners/me`, KYC upload at `POST /api/v1/partners/me/documents`, weekly working hours and accepting-work switch at `PUT /api/v1/partners/me/availability` |
| Partner admin | list, view, review documents, activate, suspend and reinstate under `/api/v1/admin/partners` |
| Users admin | suspend and reactivate under `/api/v1/admin/users` |
| Tax rules | GST rules (rate, inclusive or exclusive, HSN or SAC code) under `/api/v1/admin/tax-rules`, with `GET .../{id}/preview?amountInPaise=&interState=` showing the CGST, SGST or IGST split |
| Roles | list roles and permissions, grant and revoke under `/api/v1/admin/roles` |
| Locations | public `GET /api/v1/locations/states` and `.../states/{id}/cities`; admin create and enable or disable under `/api/v1/admin/locations` |
| Plants (public) | `GET /api/v1/plants` with search, category, city, seller, price and stock filters, sorting and paging; `GET /api/v1/plants/{id}` |
| Plants (seller) | list, create, edit, set stock, publish, unpublish and remove under `/api/v1/partners/me/plants`, and the GST rules a plant can use at `.../tax-rules` |
| Orders | customers place, list, view and cancel under `/api/v1/orders`; sellers list and view theirs under `/api/v1/partners/me/orders` |

## Plant marketplace

**Listing.** A partner with the `PlantSeller` capability can draft plants straight away, but can only publish once an admin has activated them and their profile has a city, a base location and a service radius. Published plants are shown to customers only while the seller is accepting work, their login is active and their city is switched on, so everything a customer can find can also be ordered.

**Prices** are in paise and always include GST. Only active, tax inclusive GST rules for goods can be attached to a plant. If an admin later switches the rule off, the plant cannot be ordered until the seller picks another one.

**Browsing** with `latitude` and `longitude` returns only plants whose seller delivers to that point, with the distance in kilometres, and allows `sort=Nearest`. The other sort values are `Newest`, `PriceLowToHigh` and `PriceHighToLow`.

**Ordering.** One order is for one seller. The delivery address must have a `cityId`, because GST is split differently within a state and across states. The city and its state must be switched on, and the pin must be within 100 km of the city centre when the city has one. A customer can have one unpaid order per seller at a time. The app generates a `requestId` per checkout and reuses it when retrying: a repeated request returns the first order. A `409` with code `General.ConcurrencyConflict` means someone bought the same plant at that moment, and the same request can be sent again.

**Payment.** Placing an order reserves the stock and leaves the order in `AwaitingPayment` for 30 minutes. After that a background job marks it `Expired` and puts the plants back on sale. The payments module plugs in at `Order.ConfirmPayment`, which moves the order to `Confirmed`, and it must refund a payment that arrives after the order has expired or been cancelled. Until payments are built, no order can get past `AwaitingPayment`. Sellers see the customer's phone number and address only after confirmation.

## Admin permissions

Admin endpoints check a permission as well as the Admin or SuperAdmin role: `users.read`, `users.suspend`, `partners.read`, `partners.review`, `locations.manage`, `tax.manage` and `roles.manage`. They are seeded at startup. Admin gets everything except `roles.manage`; SuperAdmin gets everything and cannot lose it. A SuperAdmin can change Admin permissions at runtime, and the change applies within five minutes because permissions are cached.

## Caching

Locations, tax rules and role permissions are cached with HybridCache. With `ConnectionStrings:Redis` set, Redis is the shared second level so all API instances agree; without it the cache is in memory only. Every change clears the related entries by tag.

## Tests

```bash
dotnet test
```

Tests run on Microsoft.Testing.Platform (configured in `global.json`).
