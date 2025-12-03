FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["Services/ExpenseManager.StatusNotifierWorker/ExpenseManager.StatusNotifierWorker.csproj", "Services/ExpenseManager.StatusNotifierWorker/"]
COPY ["Shared/ExpenseManager.Shared/ExpenseManager.Shared.csproj", "Shared/ExpenseManager.Shared/"]

RUN dotnet restore "Services/ExpenseManager.StatusNotifierWorker/ExpenseManager.StatusNotifierWorker.csproj"

COPY . .
WORKDIR "/src/Services/ExpenseManager.StatusNotifierWorker"
RUN dotnet build "ExpenseManager.StatusNotifierWorker.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "ExpenseManager.StatusNotifierWorker.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ExpenseManager.StatusNotifierWorker.dll"]

