FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build

WORKDIR /src

COPY src/PaymentGateway.Api/PaymentGateway.Api.csproj src/PaymentGateway.Api/

RUN dotnet restore src/PaymentGateway.Api/PaymentGateway.Api.csproj

COPY . .

RUN dotnet publish src/PaymentGateway.Api/PaymentGateway.Api.csproj \
    -c Release \
    --no-restore \
    -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime

WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

USER app

ENTRYPOINT ["dotnet", "PaymentGateway.Api.dll"]