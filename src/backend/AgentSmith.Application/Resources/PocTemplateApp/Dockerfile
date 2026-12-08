# The app's one image: the web built by Vite, served with the api by NestJS on port 8080.
FROM node:24-bookworm-slim AS build
WORKDIR /src
COPY package.json package-lock.json ./
COPY web/package.json web/
COPY api/package.json api/
COPY devserver/package.json devserver/
RUN npm ci --no-audit --no-fund
COPY DESIGN.md ./
COPY web web
COPY api api
RUN npm run build

# The api's production dependencies only; the preview's devserver is left out.
FROM node:24-bookworm-slim AS deps
WORKDIR /app
COPY package.json package-lock.json ./
COPY web/package.json web/
COPY api/package.json api/
COPY devserver/package.json devserver/
RUN npm ci --omit=dev --workspace api --no-audit --no-fund \
    && rm -rf devserver node_modules/devserver

FROM node:24-bookworm-slim
ENV NODE_ENV=production \
    PORT=8080
WORKDIR /app
COPY --from=deps /app ./
COPY --from=build /src/api/dist api/dist
COPY --from=build /src/web/dist web/dist
USER 10001
EXPOSE 8080
CMD ["node", "api/dist/main.js"]
