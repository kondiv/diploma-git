# syntax=docker/dockerfile:1

# ---------- Зависимости ----------
FROM node:24-alpine AS deps
WORKDIR /app
COPY package.json package-lock.json ./
RUN --mount=type=cache,target=/root/.npm \
    npm ci --no-audit --no-fund

# ---------- Dev-сервер Vite с hot reload (используется в compose.dev.yaml) ----------
FROM deps AS dev
ENV NODE_ENV=development
COPY . .
EXPOSE 5173
CMD ["npm", "run", "dev", "--", "--host", "0.0.0.0", "--port", "5173", "--strictPort"]

# ---------- Production-сборка ----------
FROM deps AS build
# Vite встраивает VITE_* в бандл при сборке; значения по умолчанию — локальный стенд из compose.yaml.
ARG VITE_OIDC_AUTHORITY=http://localhost:8081/realms/myrealm
ARG VITE_OIDC_CLIENT_ID=diplomagit-frontend
ARG VITE_API_BASE_URL=
ENV VITE_OIDC_AUTHORITY=$VITE_OIDC_AUTHORITY \
    VITE_OIDC_CLIENT_ID=$VITE_OIDC_CLIENT_ID \
    VITE_API_BASE_URL=$VITE_API_BASE_URL
COPY . .
RUN npm run build

# ---------- Раздача статики через nginx ----------
FROM nginx:1.27-alpine AS final
# Куда nginx проксирует /api и каким DNS резолвит адрес (127.0.0.11 — встроенный DNS Docker).
ENV API_UPSTREAM=http://gateway:8080 \
    NGINX_RESOLVER=127.0.0.11
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
HEALTHCHECK --interval=30s --timeout=3s --retries=3 \
    CMD wget -qO- http://127.0.0.1/healthz >/dev/null || exit 1
