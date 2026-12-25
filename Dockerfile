# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /app

COPY Myshop.sln ./
COPY src/MyShop.Core/MyShop.Core.csproj src/MyShop.Core/
COPY src/Myshop.Application/Myshop.Application.csproj src/Myshop.Application/
COPY src/Myshop.Infrastructure/Myshop.Infrastructure.csproj src/Myshop.Infrastructure/
COPY src/Myshop.Api/Myshop.Api.csproj src/Myshop.Api/

RUN dotnet restore src/Myshop.Api/Myshop.Api.csproj

COPY src/ src/
RUN dotnet publish src/Myshop.Api/Myshop.Api.csproj -c Release -o /out --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
RUN useradd -m appuser
USER appuser

COPY --from=build /out ./

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "Myshop.Api.dll"]
