FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["Services/ExpenseManager.ApprovalWorker/ExpenseManager.ApprovalWorker.csproj", "Services/ExpenseManager.ApprovalWorker/"]
COPY ["Shared/ExpenseManager.Shared/ExpenseManager.Shared.csproj", "Shared/ExpenseManager.Shared/"]

RUN dotnet restore "Services/ExpenseManager.ApprovalWorker/ExpenseManager.ApprovalWorker.csproj"

COPY . .
WORKDIR "/src/Services/ExpenseManager.ApprovalWorker"
RUN dotnet build "ExpenseManager.ApprovalWorker.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "ExpenseManager.ApprovalWorker.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ExpenseManager.ApprovalWorker.dll"]
