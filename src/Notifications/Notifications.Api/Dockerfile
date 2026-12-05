FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

COPY Directory.Build.props nuget.config ./
COPY src/Contracts/Contracts.csproj src/Contracts/
COPY src/Notifications/Notifications.Api/Notifications.Api.csproj src/Notifications/Notifications.Api/
RUN dotnet restore src/Notifications/Notifications.Api/Notifications.Api.csproj

COPY src/Contracts/ src/Contracts/
COPY src/Notifications/ src/Notifications/
RUN dotnet publish src/Notifications/Notifications.Api/Notifications.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Notifications.Api.dll"]
