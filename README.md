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
