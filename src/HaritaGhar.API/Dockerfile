# Multi-stage build: the SDK image compiles, the much smaller ASP.NET runtime image runs.
# Build from the repository root so Directory.*.props and global.json are in the context:
#   docker build -f src/HaritaGhar.API/Dockerfile -t haritaghar-api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, using only project files, so package downloads are cached until a csproj changes.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/HaritaGhar.Domain/HaritaGhar.Domain.csproj src/HaritaGhar.Domain/
COPY src/HaritaGhar.Contracts/HaritaGhar.Contracts.csproj src/HaritaGhar.Contracts/
COPY src/HaritaGhar.Application/HaritaGhar.Application.csproj src/HaritaGhar.Application/
COPY src/HaritaGhar.Infrastructure/HaritaGhar.Infrastructure.csproj src/HaritaGhar.Infrastructure/
COPY src/HaritaGhar.API/HaritaGhar.API.csproj src/HaritaGhar.API/
RUN dotnet restore src/HaritaGhar.API/HaritaGhar.API.csproj

COPY src/ src/
RUN dotnet publish src/HaritaGhar.API/HaritaGhar.API.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# The runtime image ships a non-root "app" user; running as it limits what a compromised process can touch.
USER app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "HaritaGhar.API.dll"]
