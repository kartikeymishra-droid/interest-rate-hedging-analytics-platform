FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /source
COPY global.json ./
COPY src/Hedging.Domain/Hedging.Domain.csproj src/Hedging.Domain/
COPY src/Hedging.Application/Hedging.Application.csproj src/Hedging.Application/
COPY src/Hedging.Infrastructure/Hedging.Infrastructure.csproj src/Hedging.Infrastructure/
COPY src/Hedging.Api/Hedging.Api.csproj src/Hedging.Api/
RUN dotnet restore src/Hedging.Api/Hedging.Api.csproj
COPY src/ src/
RUN dotnet publish src/Hedging.Api/Hedging.Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Hedging.Api.dll"]
