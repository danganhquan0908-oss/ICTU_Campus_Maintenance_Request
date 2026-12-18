# Stage 1: Build & Publish .NET 10 Web API + Static Frontend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project files first for Docker layer caching
COPY src/CampusMaintenance.Domain/CampusMaintenance.Domain.csproj src/CampusMaintenance.Domain/
COPY src/CampusMaintenance.Application/CampusMaintenance.Application.csproj src/CampusMaintenance.Application/
COPY src/CampusMaintenance.Infrastructure/CampusMaintenance.Infrastructure.csproj src/CampusMaintenance.Infrastructure/
COPY src/CampusMaintenance.Api/CampusMaintenance.Api.csproj src/CampusMaintenance.Api/

RUN dotnet restore src/CampusMaintenance.Api/CampusMaintenance.Api.csproj

# Copy source code and publish Release build
COPY src/ src/
RUN dotnet publish src/CampusMaintenance.Api/CampusMaintenance.Api.csproj -c Release -o /app/publish --no-restore

# Stage 2: Lightweight ASP.NET Core 10 Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish ./

ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=10000
EXPOSE 10000

# Render injects $PORT dynamically at runtime
ENTRYPOINT ["sh", "-c", "exec dotnet CampusMaintenance.Api.dll --urls http://0.0.0.0:${PORT:-10000}"]
