FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["Services/ExpenseManager.PaymentWorker/ExpenseManager.PaymentWorker.csproj", "Services/ExpenseManager.PaymentWorker/"]
COPY ["Shared/ExpenseManager.Shared/ExpenseManager.Shared.csproj", "Shared/ExpenseManager.Shared/"]

RUN dotnet restore "Services/ExpenseManager.PaymentWorker/ExpenseManager.PaymentWorker.csproj"

COPY . .
WORKDIR "/src/Services/ExpenseManager.PaymentWorker"
RUN dotnet build "ExpenseManager.PaymentWorker.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "ExpenseManager.PaymentWorker.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ExpenseManager.PaymentWorker.dll"]

