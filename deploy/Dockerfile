# Build context is the repository root (see compose.yml).

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /repo
COPY global.json ./
COPY backend/ backend/
# The OpenAPI document is only needed to generate the frontend types, which are committed.
RUN dotnet publish backend/src/Conquest.Api -c Release -o /app -p:OpenApiGenerateDocuments=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS api
WORKDIR /app
COPY --from=api-build /app .
USER app
ENTRYPOINT ["dotnet", "Conquest.Api.dll"]

FROM node:26-slim AS web-build
WORKDIR /repo/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

# Caddy serves the built app and forwards /api and /hubs, so both share one origin.
FROM caddy:2 AS web
COPY deploy/Caddyfile /etc/caddy/Caddyfile
COPY --from=web-build /repo/frontend/dist /srv
