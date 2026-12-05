FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

COPY Directory.Build.props nuget.config ./
COPY src/Contracts/Contracts.csproj src/Contracts/
COPY src/Expenses/Expenses.Domain/Expenses.Domain.csproj src/Expenses/Expenses.Domain/
COPY src/Expenses/Expenses.Application/Expenses.Application.csproj src/Expenses/Expenses.Application/
COPY src/Expenses/Expenses.Infrastructure/Expenses.Infrastructure.csproj src/Expenses/Expenses.Infrastructure/
COPY src/Expenses/Expenses.Api/Expenses.Api.csproj src/Expenses/Expenses.Api/
RUN dotnet restore src/Expenses/Expenses.Api/Expenses.Api.csproj

COPY src/ src/
RUN dotnet publish src/Expenses/Expenses.Api/Expenses.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Expenses.Api.dll"]
