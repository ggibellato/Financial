# Stage 1: Build React frontend
FROM node:26.15.1-slim AS web-build
WORKDIR /app
COPY src/Financial.Web/package*.json .
RUN --mount=type=cache,target=/root/.npm npm ci --prefer-offline --no-audit --no-fund
COPY src/Financial.Web/ .
RUN echo "API_BASE_URL=/api/v1/financial" > .env
RUN npm run build

# Stage 2: Build .NET API
FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS api-build
WORKDIR /src

COPY src/Financial.Api/Financial.Api.csproj src/Financial.Api/
COPY src/Financial.Investment.Application/Financial.Investment.Application.csproj src/Financial.Investment.Application/
COPY src/Financial.Investment.Domain/Financial.Investment.Domain.csproj src/Financial.Investment.Domain/
COPY src/Financial.Investment.Infrastructure/Financial.Investment.Infrastructure.csproj src/Financial.Investment.Infrastructure/
COPY src/Financial.CashFlow.Application/Financial.CashFlow.Application.csproj src/Financial.CashFlow.Application/
COPY src/Financial.CashFlow.Domain/Financial.CashFlow.Domain.csproj src/Financial.CashFlow.Domain/
COPY src/Financial.CashFlow.Infrastructure/Financial.CashFlow.Infrastructure.csproj src/Financial.CashFlow.Infrastructure/
COPY src/Financial.Shared.Infrastructure/Financial.Shared.Infrastructure.csproj src/Financial.Shared.Infrastructure/
COPY src/Financial.Shared.Abstractions/Financial.Shared.Abstractions.csproj src/Financial.Shared.Abstractions/
COPY src/Integrations/GoogleCore/GoogleCore.csproj src/Integrations/GoogleCore/
COPY src/Integrations/GoogleDrive/GoogleDrive.csproj src/Integrations/GoogleDrive/
COPY src/Integrations/GoogleCalendar/GoogleCalendar.csproj src/Integrations/GoogleCalendar/
COPY src/Integrations/GoogleSignIn/GoogleSignIn.csproj src/Integrations/GoogleSignIn/
COPY src/Integrations/WebPageParser/WebPageParser.csproj src/Integrations/WebPageParser/
COPY src/Integrations/Observability/Observability.csproj src/Integrations/Observability/
COPY src/Integrations/Frankfurter/Frankfurter.csproj src/Integrations/Frankfurter/

RUN --mount=type=cache,target=/root/.nuget/packages dotnet restore src/Financial.Api/Financial.Api.csproj

COPY src/Financial.Api/ src/Financial.Api/
COPY src/Financial.Investment.Application/ src/Financial.Investment.Application/
COPY src/Financial.Investment.Domain/ src/Financial.Investment.Domain/
COPY src/Financial.Investment.Infrastructure/ src/Financial.Investment.Infrastructure/
COPY src/Financial.CashFlow.Application/ src/Financial.CashFlow.Application/
COPY src/Financial.CashFlow.Domain/ src/Financial.CashFlow.Domain/
COPY src/Financial.CashFlow.Infrastructure/ src/Financial.CashFlow.Infrastructure/
COPY src/Financial.Shared.Infrastructure/ src/Financial.Shared.Infrastructure/
COPY src/Financial.Shared.Abstractions/ src/Financial.Shared.Abstractions/
COPY src/Integrations/GoogleCore/ src/Integrations/GoogleCore/
COPY src/Integrations/GoogleDrive/ src/Integrations/GoogleDrive/
COPY src/Integrations/GoogleCalendar/ src/Integrations/GoogleCalendar/
COPY src/Integrations/GoogleSignIn/ src/Integrations/GoogleSignIn/
COPY src/Integrations/WebPageParser/ src/Integrations/WebPageParser/
COPY src/Integrations/Observability/ src/Integrations/Observability/
COPY src/Integrations/Frankfurter/ src/Integrations/Frankfurter/

RUN --mount=type=cache,target=/root/.nuget/packages dotnet publish src/Financial.Api/Financial.Api.csproj -c Release -o /app/publish --no-restore

# Stage 3: Runtime — API serves both the REST endpoints and the React SPA
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16 AS final
WORKDIR /app
COPY --from=api-build /app/publish .
COPY --from=web-build /app/dist ./wwwroot/
RUN mkdir -p /app/logs /app/data && chown $APP_UID /app/logs /app/data
USER $APP_UID
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Financial.Api.dll"]
