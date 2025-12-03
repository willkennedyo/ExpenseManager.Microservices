FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["Services/ExpenseManager.AnalyticsWorker/ExpenseManager.AnalyticsWorker.csproj", "Services/ExpenseManager.AnalyticsWorker/"]
COPY ["Shared/ExpenseManager.Shared/ExpenseManager.Shared.csproj", "Shared/ExpenseManager.Shared/"]

RUN dotnet restore "Services/ExpenseManager.AnalyticsWorker/ExpenseManager.AnalyticsWorker.csproj"

COPY . .
WORKDIR "/src/Services/ExpenseManager.AnalyticsWorker"
RUN dotnet build "ExpenseManager.AnalyticsWorker.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "ExpenseManager.AnalyticsWorker.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ExpenseManager.AnalyticsWorker.dll"]

