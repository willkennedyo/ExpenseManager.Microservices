FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["Services/ExpenseManager.VerificationWorker/ExpenseManager.VerificationWorker.csproj", "Services/ExpenseManager.VerificationWorker/"]
COPY ["Shared/ExpenseManager.Shared/ExpenseManager.Shared.csproj", "Shared/ExpenseManager.Shared/"]
RUN dotnet restore "Services/ExpenseManager.VerificationWorker/ExpenseManager.VerificationWorker.csproj"
COPY . .
WORKDIR "/src/Services/ExpenseManager.VerificationWorker"
RUN dotnet build "ExpenseManager.VerificationWorker.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "ExpenseManager.VerificationWorker.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ExpenseManager.VerificationWorker.dll"]

