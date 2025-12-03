FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["Services/ExpenseManager.ValidationWorker/ExpenseManager.ValidationWorker.csproj", "Services/ExpenseManager.ValidationWorker/"]
COPY ["Shared/ExpenseManager.Shared/ExpenseManager.Shared.csproj", "Shared/ExpenseManager.Shared/"]

RUN dotnet restore "Services/ExpenseManager.ValidationWorker/ExpenseManager.ValidationWorker.csproj"

COPY . .
WORKDIR "/src/Services/ExpenseManager.ValidationWorker"
RUN dotnet build "ExpenseManager.ValidationWorker.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "ExpenseManager.ValidationWorker.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ExpenseManager.ValidationWorker.dll"]

