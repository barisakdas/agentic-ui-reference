# Build context: repository root
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json Directory.Build.props ./
COPY src/backend/ src/backend/
RUN dotnet publish src/backend/AgenticUI.Api -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# The demo database is recreated on every start, so it needs no volume.
ENV ConnectionStrings__Default="Data Source=/tmp/agentic-ui.db"
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "AgenticUI.Api.dll"]
