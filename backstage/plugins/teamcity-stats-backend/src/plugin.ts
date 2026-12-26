import { coreServices, createBackendPlugin } from '@backstage/backend-plugin-api';
import { Router } from 'express';

const paths = ['summary', 'pipelines', 'timeseries', 'failures', 'tests', 'builds'] as const;

export const e2eAnalyticsPlugin = createBackendPlugin({
  pluginId: 'e2e-analytics',
  register(env) {
    env.registerInit({
      deps: { http: coreServices.httpRouter, config: coreServices.rootConfig },
      async init({ http, config }) {
        const apiBase = config.getString('e2eAnalytics.apiBaseUrl').replace(/\/$/, '');
        const router = Router();
        for (const path of paths) {
          router.get(`/${path}`, async (request, response) => {
            try {
              const query = request.url.includes('?') ? request.url.slice(request.url.indexOf('?')) : '';
              const target = new URL(`/api/analytics/${path}${query}`, apiBase);
              const result = await fetch(target, { headers: { Accept: 'application/json' } });
              response.status(result.status).type(result.headers.get('content-type') ?? 'application/json').send(await result.text());
            } catch (error) {
              response.status(502).json({ error: error instanceof Error ? error.message : 'Analytics API request failed' });
            }
          });
        }
        http.use(router);
      },
    });
  },
});
