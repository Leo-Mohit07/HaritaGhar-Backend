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
dotnet user-secrets set "Encryption:Key" "<random string, at least 32 characters>"
dotnet user-secrets set "InitialAdmin:Email" "<your admin email>"
dotnet user-secrets set "InitialAdmin:Password" "<at least 12 characters>"
dotnet user-secrets set "RabbitMq:Host" "localhost"
dotnet user-secrets set "RabbitMq:Username" "<user>"
dotnet user-secrets set "RabbitMq:Password" "<password>"
dotnet user-secrets set "Razorpay:KeyId" "<test key id>"
dotnet user-secrets set "Razorpay:KeySecret" "<test key secret>"
dotnet user-secrets set "Razorpay:WebhookSecret" "<the secret you chose for the webhook>"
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

Domain events raised by entities are written to the `outbox_messages` table in the same transaction as the change that produced them. A background publisher then sends them to RabbitMQ (see Messaging below).

## Messaging

`OutboxPublisherService` polls `outbox_messages` every two seconds and publishes pending domain events to RabbitMQ through MassTransit.

- **Nothing is lost.** A row is marked processed only after RabbitMQ confirms the message. If RabbitMQ is down, events wait in the table and go out when it is back.
- **Delivery is at least once.** A crash between the confirmation and the commit sends a message again. The broker `MessageId` is the event's `EventId`, so consumers must use it to ignore repeats.
- **Order is not guaranteed.** Retries and several API instances can reorder events, so consumers should compare `OccurredOnUtc` where it matters.
- **A message that fails is retried forever**, with a pause that grows to `Outbox:MaxRetryDelaySeconds`. Find these rows with `SELECT id, type, retry_count, error FROM outbox_messages WHERE processed_on_utc IS NULL AND error IS NOT NULL`.
- **Events without a subscriber are dropped by RabbitMQ.** It only keeps a message for queues that already exist, so a new consumer does not see events published before it was first deployed. On a server, leave `RabbitMq:Host` empty until the first consumer is deployed; events then wait in the outbox and are all published once it is set.

Settings are under `RabbitMq` (`Host`, `Port`, `VirtualHost`, `Username`, `Password`, `UseTls`) and `Outbox`. With `RabbitMq:Host` empty the API runs normally, logs a warning and leaves events in the outbox.

MassTransit is pinned to 8.x, the last Apache-2.0 version. Version 9 and later need a licence from Massient.

## Running with Docker Compose

```bash
cp .env.example .env   # then fill in POSTGRES_PASSWORD, RABBITMQ_PASSWORD, JwtSettings__Secret, Otp__Pepper, Encryption__Key and InitialAdmin__*
docker compose up --build
```

The API listens on `http://localhost:8080`, and the RabbitMQ management page on `http://localhost:15672`. With `Database__ApplyMigrationsOnStartup=true` it migrates the database on start and creates the first SuperAdmin from `InitialAdmin__*` if no admin exists yet. PostgreSQL, Redis and RabbitMQ can only be reached from the same machine.

## Architecture

A modular monolith in four layers. Each module (Users, Customers, Partners, Locations, Taxes, Marketplace, Payments, and later rentals and contracts) has its own folder in every layer and its own PostgreSQL schema.

- **Domain**: aggregates, value objects (`PhoneNumber`, `Email`, `Money` in paise, `GeoCoordinate` with six decimal places), domain events and `Result`/`Error`. Business rules live on the aggregates and take the current time as a parameter so they are deterministic in tests.
- **Application**: one MediatR command or query per use case, a FluentValidation validator for each, and handlers that return `Result`. A pipeline validates every request and logs its outcome and duration.
- **Infrastructure**: EF Core mappings, repositories, read-side queries, JWT, BCrypt, the WhatsApp OTP sender and the outbox interceptor.
- **API**: thin controllers that map `Contracts` request bodies to commands and `Result` errors to problem+json responses. Routes are versioned under `/api/v1` so they can be mapped one to one in the Ocelot gateway later.

The building blocks, the auth flow and the customer and partner models were ported from the ZigoNow codebase and adapted: one database instead of one per service, the transactional outbox instead of publishing after commit, and HaritaGhar-specific partner capabilities instead of vehicles and dispatch clusters.

## Authentication

Customers and partners sign in with a phone number and a one time code. Staff sign in with email, password and a code from an authenticator app.

| Endpoint | Purpose |
|---|---|
| `POST /api/v1/auth/otp/send` | Send a 6 digit code by WhatsApp (default) or SMS. Limited to 3 codes per number per 10 minutes and 10 requests per IP per minute. |
| `POST /api/v1/auth/otp/verify` | Verify the code. Creates the account on first sign in with the requested role (Customer or Partner); a returning user keeps the roles they have. Returns `roles`, an access token (15 minutes) and a refresh token. |
| `POST /api/v1/auth/refresh` | Rotate the refresh token. Reusing an old refresh token signs the user out everywhere. The new tokens carry the account's current roles. |
| `POST /api/v1/auth/admin/login` | Staff sign in with email, password and `code`. |
| `POST /api/v1/auth/admin/password` | Change a staff password, also to replace a temporary one. Signs out everywhere. |
| `POST /api/v1/auth/admin/mfa/setup` | Get a secret for the authenticator app (`setupUri` is what the QR code shows) and 8 recovery codes. |
| `POST /api/v1/auth/logout` | Sign out this device, or every device with `allDevices: true`. |
| `GET /api/v1/auth/me` | Current account, its devices and, for staff, its permissions. |

OTP codes are stored only as an HMAC with `Otp:Pepper`, never in plain text and never in the outbox. The requested channel is tried first and the other configured channel second, so a WhatsApp outage falls back to SMS (StartMessaging, settings under `Sms:StartMessaging`) and the other way round. In Development, if neither is configured, the code is written to the API log so the apps can be built without provider accounts. Outside Development a missing provider fails the request.

### Buying and selling with one number

One phone number is one account, and it can hold the Customer role, the Partner role or both. An account gets the second role by creating the other profile: a customer calls `POST /api/v1/partners/me`, a partner calls `POST /api/v1/customers/me`. Signing in with a different `role` does not add it.

- **Refresh right after creating the second profile.** The access token in hand still has the old roles, so the new endpoints answer 403 until `POST /api/v1/auth/refresh`.
- An account that sells follows the partner rules, also while it buys: one signed-in device and a refresh token of 7 days instead of 30. A customer who starts selling is signed out on every other device.
- A new seller still needs KYC and approval before anything is on sale. Suspending the partner profile stops the selling only; suspending the account stops both.
- Nobody can order from their own shop (`Order.OwnShop`).
- Staff accounts cannot buy or sell, and a phone account can never become a staff account. A database constraint enforces this too.

### Staff sign-in

The error code of `admin/login` says what comes next:

| Code | What to do |
|---|---|
| `Auth.PasswordChangeRequired` | The password is temporary. Call `admin/password`. |
| `Auth.MfaSetupRequired` | Call `admin/mfa/setup`, show the QR code, then sign in with a code from the app. That first code switches it on. |
| `Auth.MfaCodeRequired` | Ask for the code, or a recovery code. |
| `Auth.TemporaryPasswordExpired` | Three days have passed. Someone has to reset the password again. |

Five wrong passwords or codes lock the account for 15 minutes. The answer is the same `Auth.InvalidCredentials` as for an unknown email, so nobody can find out which emails belong to staff.

There is no "forgot password" mail yet. Another staff member with `staff.manage` resets it, so **create a second SuperAdmin early** and keep the recovery codes safe.

WhatsApp delivery needs an approved **authentication** template whose name is set in `WhatsApp:OtpTemplateName` (default `haritaghar_otp`), with a copy-code button.

## Modules in this release

| Area | Endpoints |
|---|---|
| Customers | `POST/GET/PUT /api/v1/customers/me`, address add, update, delete and set default under `/api/v1/customers/me/addresses` |
| Partners | `POST/GET/PUT /api/v1/partners/me`, KYC upload at `POST /api/v1/partners/me/documents` (form fields `documentType` and `file`), weekly working hours and accepting-work switch at `PUT /api/v1/partners/me/availability` |
| Partner admin | list, view, download and review documents, activate, suspend and reinstate under `/api/v1/admin/partners` |
| Users admin | find, view, suspend and reactivate customers and partners under `/api/v1/admin/users` |
| Staff | add, change role, reset password or authenticator, suspend and reactivate under `/api/v1/admin/staff` |
| Audit log | `GET /api/v1/admin/audit-log`, by person, record, action and time |
| Tax rules | GST rules (rate, inclusive or exclusive, HSN or SAC code) under `/api/v1/admin/tax-rules`, with `GET .../{id}/preview?amountInPaise=&interState=` showing the CGST, SGST or IGST split |
| Roles | create, rename and delete staff roles and choose their permissions under `/api/v1/admin/roles` |
| Locations | public `GET /api/v1/locations/states`, `.../states/{id}/districts`, `.../states/{id}/cities?districtId=` and `.../postal-codes/{code}`; admin create, rename and enable or disable under `/api/v1/admin/locations` |
| Master data | lists such as units, crops and equipment types; see [Master data](#master-data) |
| KYC rules | which documents each partner type needs, under `/api/v1/admin/kyc-requirements` |
| Commission | HaritaGhar's rate per partner type, with start dates, under `/api/v1/admin/commission-rates` |
| Plants (public) | `GET /api/v1/plants` with search, category, city, seller, price and stock filters, sorting and paging; `GET /api/v1/plants/{id}` |
| Plants (seller) | list, create, edit, set stock, publish, unpublish and remove under `/api/v1/partners/me/plants`, and the GST rules a plant can use at `.../tax-rules` |
| Payments | pay for an order, see its refunds, and the Razorpay webhook; see [Payments](#payments) |
| Orders | customers place, list, view and cancel under `/api/v1/orders`; sellers list and view theirs under `/api/v1/partners/me/orders` |

## Master data

The `AddMasterData` migration fills a new database with 36 states and union territories, 791 districts, 7,257 cities, 19,532 PIN codes, 26 GST rules and the lists below. Sources and known gaps are in [SOURCES.md](src/HaritaGhar.Infrastructure/Persistence/Migrations/SeedData/SOURCES.md). It runs once per database, so later deployments never undo what an admin changed.

**The GST rates still need an accountant's confirmation before real sales.**

**Lists.** `GET /api/v1/master-data/{list}` is public and returns the active entries, with Hindi names under `translations`. The lists are `plant-categories`, `units`, `equipment-types`, `worker-skills`, `care-services`, `land-types`, `soil-types`, `crops` and `reasons`. Admins see hidden entries too, and add, edit and hide them under `/api/v1/admin/master-data/{list}`. An entry's `code` is what other records store, so it never changes, and entries are hidden rather than deleted. A plant's `category` is a code from `plant-categories`.

**PIN codes.** `GET /api/v1/locations/postal-codes/{code}` returns the state, district and cities for an address form. A PIN code that crosses a border returns several areas, the likeliest first. An order is refused when the city chosen for the address is in a state its PIN code does not reach, because the state decides the GST split.

**KYC rules.** Every partner type starts with Aadhaar, PAN, bank account and selfie. A partner with several types needs the documents of all of them. New rules apply the next time someone is activated or reinstated; active partners stay active.

**KYC files.** JPEG, PNG or PDF up to 5 MB, checked by content. They are encrypted with `Encryption:Key` and stored in PostgreSQL, never at a public address. Opening one needs `partners.kyc` and is written to the audit log. **Back up `Encryption:Key` apart from the database**: without it no KYC file or authenticator can be read again.

**Second look.** An active partner who changes their name or business name, or adds a type of work, goes back to `PendingVerification`, and so does one whose required document is rejected. The shop closes until an admin activates it again; `reviewReason` says why. Orders already placed carry on.

**Commission.** No rate is set, because it is a business decision. A new rate starts now or later, never in the past, and only one that has not started can be withdrawn. Nothing deducts commission yet.

## Plant marketplace

**Listing.** A partner with the `PlantSeller` capability can draft plants straight away, but can only publish once an admin has activated them and their profile has a city, a base location and a service radius. Published plants are shown to customers only while the seller is accepting work, their login is active and their city is switched on, so everything a customer can find can also be ordered.

**Prices** are in paise and always include GST. Only active, tax inclusive GST rules for goods can be attached to a plant. If an admin later switches the rule off, the plant cannot be ordered until the seller picks another one.

**Browsing** with `latitude` and `longitude` returns only plants whose seller delivers to that point, with the distance in kilometres, and allows `sort=Nearest`. The other sort values are `Newest`, `PriceLowToHigh` and `PriceHighToLow`.

**Ordering.** One order is for one seller. The delivery address must have a `cityId`, because GST is split differently within a state and across states. The city and its state must be switched on, and the pin must be within 100 km of the city centre when the city has one. A customer can have one unpaid order per seller at a time. The app generates a `requestId` per checkout and reuses it when retrying: a repeated request returns the first order. A `409` with code `General.ConcurrencyConflict` means someone bought the same plant at that moment, and the same request can be sent again.

**Payment.** Placing an order reserves the stock and leaves the order in `AwaitingPayment` for 30 minutes. A successful payment moves it to `Confirmed`. Otherwise a background job marks it `Expired` and puts the plants back on sale. Sellers see the customer's phone number and address only after confirmation.

## Payments

Orders are paid through Razorpay. Card and UPI details never reach this API.

| Endpoint | Purpose |
|---|---|
| `POST /api/v1/orders/{id}/payment` | Start paying. Returns the key id, Razorpay order id and amount to open Razorpay Checkout with. Calling it again returns the same Razorpay order. |
| `POST /api/v1/orders/{id}/payment/confirm` | Send the `razorpay_payment_id` and `razorpay_signature` from Checkout's success callback to get the result straight away. `Pending` means the bank has not finished, so poll the next endpoint. |
| `GET /api/v1/orders/{id}/payment` | Payment status, order status and any refunds. |
| `POST /api/v1/webhooks/razorpay` | Called by Razorpay. Rejected without a valid signature. |
| `GET /api/v1/admin/refunds`, `POST /api/v1/admin/refunds/{id}/retry` | See refunds and retry failed ones. Needs `payments.manage`. |

**Setup.** Set `Razorpay:KeyId` and `Razorpay:KeySecret`. In the Razorpay dashboard add a webhook to `https://<your host>/api/v1/webhooks/razorpay` for the events `payment.captured`, `order.paid`, `refund.processed` and `refund.failed`, choose a secret, and set the same value as `Razorpay:WebhookSecret`. Without keys the API still runs and starting a payment returns a `503`. Live keys without a webhook secret stop the API at startup.

**How an order gets confirmed.** The webhook, the app's confirm call and a background check all go through the same code, so it does not matter which comes first or how often each one comes. The background check asks Razorpay directly 5 minutes after the payment was started and then less and less often for two days, which covers lost webhooks. Unpaid orders are also checked with Razorpay just before they expire. If Razorpay does not answer, the order keeps its stock for up to two more hours.

**Automatic refunds.** All of the money goes back when a payment arrives after the order has expired or been cancelled, when an order is paid twice, or when the amount is less than the total. The refund is saved together with that decision and then sent by a background job, which retries for about a day. After that the refund becomes `Failed` and waits for an admin.

**Not built yet.** Cancelling an order that is already paid, and paying sellers their share. A refund made by hand in the Razorpay dashboard for a confirmed order is logged but does not change the order.

## Staff, roles and permissions

There are two kinds of staff account. A **SuperAdmin** can do everything, always. An **Admin** can do what their role allows. Six roles exist from the start: Admin, Support, KYC reviewer, Finance, Catalogue and Operations. Their permissions can be changed, and more roles can be created.

Every admin endpoint checks a permission: `users.read`, `users.suspend`, `partners.read`, `partners.kyc`, `partners.review`, `locations.manage`, `tax.manage`, `payments.manage`, `masterdata.manage`, `kyc.manage`, `commission.manage`, `roles.manage`, `staff.manage` and `audit.read`. No role starts with the last five.

- A suspension, role change, password reset or "sign out everywhere" stops staff on their next request. With several API instances and no Redis it can take up to a minute.
- Nobody can hand out a permission they do not have, change their own role or account, or manage someone with more rights than they have. Only a SuperAdmin can create or manage a SuperAdmin.
- Suspending a staff member takes `staff.manage`, not `users.suspend`.

**Audit log.** Every command a staff member runs is recorded with who, when, from which address and what they asked for, in the same transaction as the change. So are staff sign-ins and every look at a KYC file, a partner profile or a customer account. A database trigger refuses changes and deletes. Mark a query with `IAuditedQuery` when it shows personal data; commands need nothing.

## Network settings

| Setting | Purpose |
|---|---|
| `Network:AllowedOrigins` | Websites that may call the API from a browser, such as the admin panel. Empty means none. |
| `Network:TrustedProxies` | Addresses or ranges of the gateway or load balancer. **Set this on a server behind one**, otherwise all users share one request limit and logs show the proxy's address. |
| `Network:RequestsPerMinutePerUser`, `Network:RequestsPerMinutePerAddress` | General limits, 300 for a signed-in user and 600 for an address. Sign-in endpoints allow 10. Each API instance counts separately. |

## Caching

Locations, master data lists, tax rules and role permissions are cached with HybridCache. With `ConnectionStrings:Redis` set, Redis is the shared second level so all API instances agree; without it the cache is in memory only. Every change clears the related entries by tag.

## Tests

```bash
dotnet test
```

Tests run on Microsoft.Testing.Platform (configured in `global.json`). The outbox delivery tests and the API tests start PostgreSQL and RabbitMQ in containers, and are skipped when Docker is not running.
