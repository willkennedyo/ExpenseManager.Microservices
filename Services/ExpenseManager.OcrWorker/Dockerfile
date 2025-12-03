FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copiar todos os arquivos .csproj necessários
COPY ["Services/ExpenseManager.OcrWorker/ExpenseManager.OcrWorker.csproj", "Services/ExpenseManager.OcrWorker/"]
COPY ["Shared/ExpenseManager.Shared/ExpenseManager.Shared.csproj", "Shared/ExpenseManager.Shared/"]

# Restaurar as dependências
RUN dotnet restore "Services/ExpenseManager.OcrWorker/ExpenseManager.OcrWorker.csproj"

# Copiar todo o código fonte
COPY . .

# Compilar o projeto
WORKDIR "/src/Services/ExpenseManager.OcrWorker"
RUN dotnet build "ExpenseManager.OcrWorker.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "ExpenseManager.OcrWorker.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ExpenseManager.OcrWorker.dll"]