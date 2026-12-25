# MyShop backend

MyShop is an e-commerce portfolio project built with ASP.NET Core 9, ASP.NET Core Identity, EF Core, PostgreSQL and SignalR. There is no hosted instance.

The API exposes a product catalog, shopping carts, orders, vendor features and social outfit feeds. The companion [React storefront](https://github.com/kopa90210/frontend-arc/tree/review/myshop-source) uses HTTP endpoints under `/api` and the order notification hub.

| Project | Responsibility |
| --- | --- |
| Myshop.Api | HTTP controllers, authentication and real-time connections |
| Myshop.Application | Application services and business workflows |
| MyShop.Core | Domain models and repository contracts |
| Myshop.Infrastructure | EF Core persistence, migrations and external service implementations |

## Build and test

From the repository root with the .NET 9 SDK installed:

```sh
dotnet restore Myshop.sln
dotnet build Myshop.sln -c Release --no-restore
dotnet test Myshop.sln -c Release --no-build
```

The API integration tests use an isolated in-memory database and disposable accounts. The portfolio snapshot includes role initialization. Sample customer accounts, seed passwords, uploaded images and deployment credentials are excluded.
