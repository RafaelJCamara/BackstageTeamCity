import { createFrontendPlugin, PageBlueprint } from '@backstage/frontend-plugin-api';
import AssessmentIcon from '@material-ui/icons/Assessment';

const statsPage = PageBlueprint.make({
  params: {
    path: '/e2e-analytics',
    title: 'E2E Analytics',
    icon: <AssessmentIcon />,
    loader: () => import('./page').then(module => <module.TeamCityStatsPage />),
  },
});

export const teamcityStatsPlugin = createFrontendPlugin({
  pluginId: 'e2e-analytics',
  title: 'E2E Analytics',
  icon: <AssessmentIcon />,
  extensions: [statsPage],
});
