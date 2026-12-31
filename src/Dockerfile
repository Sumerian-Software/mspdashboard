FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY . .
RUN dotnet publish Host/mspdashboard.Host/mspdashboard.Host.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
ENV ASPNETCORE_URLS=http://+:8080
ENV DataProtection__KeysPath=/var/mspdashboard/keys
COPY --from=build /app/publish .
RUN mkdir -p /var/mspdashboard/keys \
    && chown -R $APP_UID:$APP_UID /var/mspdashboard
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "mspdashboard.Host.dll"]
