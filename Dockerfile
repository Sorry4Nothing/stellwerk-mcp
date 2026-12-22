# Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/Stellwerk.Mcp/Stellwerk.Mcp.csproj src/Stellwerk.Mcp/packages.lock.json src/Stellwerk.Mcp/
RUN dotnet restore src/Stellwerk.Mcp --locked-mode
COPY src/Stellwerk.Mcp src/Stellwerk.Mcp
RUN dotnet publish src/Stellwerk.Mcp -c Release --no-restore -o /app

# Laufzeit: ohne Root (der Benutzer "app" ist im Basisimage vorhanden)
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENV MCP_PORT=8081
EXPOSE 8081
ENTRYPOINT ["dotnet", "Stellwerk.Mcp.dll"]
