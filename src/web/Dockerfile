# Web image: build the Angular app, then serve it with non-root nginx on port 8080.
# Build context: src/web.  Run: docker build -t reqmapper-web src/web

# ---- build: production Angular build (output: dist/web/browser) ----
FROM node:24-alpine AS build
ENV NG_CLI_ANALYTICS=false
WORKDIR /src

# Dependencies first, so this layer is cached until the lock file changes.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .
RUN npm run build

# ---- final: nginx-unprivileged runs as a non-root user and listens on 8080 ----
FROM nginxinc/nginx-unprivileged:1.31-alpine AS final

# The image entrypoint renders /etc/nginx/templates/*.template into /etc/nginx/conf.d,
# replacing only the environment variables that are defined (compose sets them).
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY nginx/security-headers.conf /etc/nginx/snippets/security-headers.conf
COPY --from=build /src/dist/web/browser /usr/share/nginx/html

EXPOSE 8080
