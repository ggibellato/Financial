# Stage 1: Build React frontend
FROM node:24.13.0-slim AS web-build
WORKDIR /app
COPY Financial.Web/package*.json .
RUN --mount=type=cache,target=/root/.npm npm ci --prefer-offline --no-audit --no-fund
COPY Financial.Web/ .
RUN echo "API_BASE_URL=/api/v1/financial" > .env
RUN npm run build

# Stage 2: Build .NET API
FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS api-build
WORKDIR /src

COPY Financial.slnx .
COPY Financial.Api/Financial.Api.csproj Financial.Api/
COPY Financial.Investment.Application/Financial.Investment.Application.csproj Financial.Investment.Application/
COPY Financial.Investment.Domain/Financial.Investment.Domain.csproj Financial.Investment.Domain/
COPY Financial.Investment.Infrastructure/Financial.Investment.Infrastructure.csproj Financial.Investment.Infrastructure/
COPY Financial.CashFlow.Application/Financial.CashFlow.Application.csproj Financial.CashFlow.Application/
COPY Financial.CashFlow.Domain/Financial.CashFlow.Domain.csproj Financial.CashFlow.Domain/
COPY Financial.CashFlow.Infrastructure/Financial.CashFlow.Infrastructure.csproj Financial.CashFlow.Infrastructure/
COPY Financial.Shared.Infrastructure/Financial.Shared.Infrastructure.csproj Financial.Shared.Infrastructure/
COPY Financial.Shared.Abstractions/Financial.Shared.Abstractions.csproj Financial.Shared.Abstractions/
COPY Integrations/GoogleCore/GoogleCore.csproj Integrations/GoogleCore/
COPY Integrations/GoogleDrive/GoogleDrive.csproj Integrations/GoogleDrive/
COPY Integrations/GoogleCalendar/GoogleCalendar.csproj Integrations/GoogleCalendar/
COPY Integrations/WebPageParser/WebPageParser.csproj Integrations/WebPageParser/
COPY Integrations/Observability/Observability.csproj Integrations/Observability/
COPY Integrations/Frankfurter/Frankfurter.csproj Integrations/Frankfurter/

RUN --mount=type=cache,target=/root/.nuget/packages dotnet restore Financial.Api/Financial.Api.csproj

COPY Financial.Api/ Financial.Api/
COPY Financial.Investment.Application/ Financial.Investment.Application/
COPY Financial.Investment.Domain/ Financial.Investment.Domain/
COPY Financial.Investment.Infrastructure/ Financial.Investment.Infrastructure/
COPY Financial.CashFlow.Application/ Financial.CashFlow.Application/
COPY Financial.CashFlow.Domain/ Financial.CashFlow.Domain/
COPY Financial.CashFlow.Infrastructure/ Financial.CashFlow.Infrastructure/
COPY Financial.Shared.Infrastructure/ Financial.Shared.Infrastructure/
COPY Financial.Shared.Abstractions/ Financial.Shared.Abstractions/
COPY Integrations/GoogleCore/ Integrations/GoogleCore/
COPY Integrations/GoogleDrive/ Integrations/GoogleDrive/
COPY Integrations/GoogleCalendar/ Integrations/GoogleCalendar/
COPY Integrations/WebPageParser/ Integrations/WebPageParser/
COPY Integrations/Observability/ Integrations/Observability/
COPY Integrations/Frankfurter/ Integrations/Frankfurter/

RUN --mount=type=cache,target=/root/.nuget/packages dotnet publish Financial.Api/Financial.Api.csproj -c Release -o /app/publish --no-restore

# Stage 3: Runtime — API serves both the REST endpoints and the React SPA
FROM mcr.microsoft.com/dotnet/aspnet:10.0.15 AS final
WORKDIR /app
COPY --from=api-build /app/publish .
COPY --from=web-build /app/dist ./wwwroot/
RUN mkdir -p /app/logs /app/data && chown $APP_UID /app/logs /app/data
USER $APP_UID
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Financial.Api.dll"]
