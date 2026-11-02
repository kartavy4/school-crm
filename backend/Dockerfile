FROM mcr.microsoft.com/dotnet/sdk:10.0.402-alpine3.24 AS restore
WORKDIR /source
COPY global.json ./
COPY backend/SchoolCRM.slnx backend/Directory.Build.props backend/
COPY backend/src/SchoolCRM.Domain/*.csproj backend/src/SchoolCRM.Domain/packages.lock.json backend/src/SchoolCRM.Domain/
COPY backend/src/SchoolCRM.Application/*.csproj backend/src/SchoolCRM.Application/packages.lock.json backend/src/SchoolCRM.Application/
COPY backend/src/SchoolCRM.Infrastructure/*.csproj backend/src/SchoolCRM.Infrastructure/packages.lock.json backend/src/SchoolCRM.Infrastructure/
COPY backend/src/SchoolCRM.Api/*.csproj backend/src/SchoolCRM.Api/packages.lock.json backend/src/SchoolCRM.Api/
COPY backend/tests/SchoolCRM.UnitTests/*.csproj backend/tests/SchoolCRM.UnitTests/packages.lock.json backend/tests/SchoolCRM.UnitTests/
COPY backend/tests/SchoolCRM.IntegrationTests/*.csproj backend/tests/SchoolCRM.IntegrationTests/packages.lock.json backend/tests/SchoolCRM.IntegrationTests/
RUN dotnet restore backend/SchoolCRM.slnx --locked-mode

FROM restore AS build
COPY backend/ backend/
RUN dotnet build backend/SchoolCRM.slnx -c Release --no-restore

FROM build AS test
CMD ["dotnet", "test", "backend/SchoolCRM.slnx", "-c", "Release", "--no-build"]

FROM build AS publish
RUN dotnet publish backend/src/SchoolCRM.Api/SchoolCRM.Api.csproj -c Release --no-build --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0.13-alpine3.24 AS runtime
WORKDIR /app
RUN apk add --no-cache tzdata \
    && mkdir -p /var/lib/schoolcrm/keys \
    && chown "$APP_UID" /var/lib/schoolcrm/keys \
    && chmod 700 /var/lib/schoolcrm/keys
COPY --from=publish /app/publish ./
ENV ASPNETCORE_HTTP_PORTS=8080
ENV ASPNETCORE_ENVIRONMENT=Production
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=5s --start-period=15s --retries=3 \
  CMD wget -q -O /dev/null http://127.0.0.1:8080/api/health/ready || exit 1
ENTRYPOINT ["dotnet", "SchoolCRM.Api.dll"]
