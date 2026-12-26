FROM node:24-bookworm-slim
WORKDIR /app/backstage
COPY backstage/ ./
RUN corepack enable && yarn install --immutable
RUN yarn workspace app build
EXPOSE 3000 7007
CMD ["yarn", "start", "backend", "--config", "/app/backstage/app-config.yaml", "--config", "/app/backstage/app-config.compose.yaml"]
