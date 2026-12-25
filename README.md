# MyShop · E-commerce API

ASP.NET Core 9 · C# · Entity Framework Core · PostgreSQL · SignalR

MyShop connects a product catalog, shopping carts and vendor orders with a social wardrobe. Shoppers can save items and share outfits. Vendors receive live order updates through an authenticated SignalR connection.

[React storefront](https://github.com/kopa90210/frontend-arc) · [API controllers](src/Myshop.Api/Controllers) · [Integration tests](tests/Myshop.Api.Tests)

## Follow an order

```mermaid
flowchart TD
    A[React storefront] -->|HTTP| B[Orders controller]
    B --> C[Order service]
    C --> D[Order repository]
    D -->|EF Core| E[(PostgreSQL)]
    C --> F[SignalR order notifier]
    F -->|newOrder| G[Vendor group]
```

1. Start with [OrdersController](src/Myshop.Api/Controllers/OrdersController.cs) for the HTTP entry point.
2. Follow [OrderService](src/Myshop.Application/Services/OrderService.cs) into [OrderRepo](src/Myshop.Infrastructure/Repo/OrderRepo.cs) to inspect how orders are stored.
3. Compare [the notifier](src/Myshop.Api/Hubs/SignalROrderNotifier.cs) with [the hub](src/Myshop.Api/Hubs/OrderHubs.cs) to see how vendor updates reach connected clients at `/hubs/orders`.

## Project map

| Project | What to review |
| --- | --- |
| [API](src/Myshop.Api) | Controllers, ASP.NET Core Identity, JWT authentication and SignalR |
| [Application](src/Myshop.Application) | Order and product workflows, service interfaces |
| [Core](src/MyShop.Core) | Domain models and repository contracts |
| [Infrastructure](src/Myshop.Infrastructure) | Database context, repositories and PostgreSQL migrations |

## Build and test

Run from the repository root with the .NET 9 SDK.

```sh
dotnet restore Myshop.sln
dotnet build Myshop.sln -c Release --no-restore
dotnet test Myshop.sln -c Release --no-build
```

The integration tests use an isolated in-memory database and disposable accounts. [AccessTests](tests/Myshop.Api.Tests/AccessTests.cs) covers admin permissions, public catalog reads and cart ownership. [OrderHubTests](tests/Myshop.Api.Tests/OrderHubTests.cs) covers the real-time channel. Run against PostgreSQL separately to verify database-specific behavior.

## Run locally

This is a source portfolio with no hosted instance. Use a dedicated local PostgreSQL database and the EF Core 9 CLI. Set these environment variables in your development shell before starting the API.

| Variable | Local setting |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Development` enables Swagger |
| `MYSHOP_DB_CONNECTION` | PostgreSQL connection string for the local database |
| `MYSHOP_JWT_KEY` | Private, randomly generated signing key of at least 32 bytes |
| `MYSHOP_ALLOWED_ORIGINS` | Optional for the default storefront origin `http://localhost:5173` |

The [design-time factory](src/Myshop.Infrastructure/Context/AppDbContextFactory.cs) reads API configuration separately from the runtime environment. Pass the local connection explicitly when applying migrations. In PowerShell, start at the repository root.

```powershell
cd src/Myshop.Infrastructure
dotnet ef database update --startup-project ../Myshop.Api --connection "$env:MYSHOP_DB_CONNECTION"
cd ../..
dotnet run --project src/Myshop.Api --no-launch-profile -- --urls http://localhost:5000
```

Open [Swagger](http://localhost:5000/swagger) and start the [storefront](https://github.com/kopa90210/frontend-arc#run-locally). Role initialization is included. Sample accounts, uploaded images and deployment credentials are excluded. Keep secrets out of version control.
