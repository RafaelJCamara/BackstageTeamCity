import { useEffect, useState } from 'react';
import { Content, Header, InfoCard, Page, Progress, Table, WarningPanel } from '@backstage/core-components';
import { Grid, Typography } from '@material-ui/core';
import { useTheme } from '@material-ui/core/styles';
import { fetchApiRef, useApi } from '@backstage/core-plugin-api';

type Summary = { totalBuilds: number; successfulBuilds: number; failedBuilds: number; totalTestExecutions: number; passedTests: number; failedTests: number; ignoredTests: number; testPassRate: number; buildSuccessRate: number };
type Pipeline = { configurationId: string; totalBuilds: number; failedTestCount: number; testPassRate: number; latestBuild?: { buildNumber: string; buildStatus: string; buildUrl?: string } };
type Build = { buildConfigurationId: string; buildNumber: string; buildStatus: string; finishedAt: string; buildUrl?: string; totalTests: number; passedTests: number; failedTests: number; ignoredTests: number };
type Point = { timestamp: string; passedTests: number; failedTests: number; ignoredTests: number };
type Failure = { testName: string; status: string; failureCount: number; durationMs?: number; buildNumber: string; configurationId: string; buildUrl?: string };
type Test = { testName: string; configurationId: string; executionCount: number; failureCount: number; status: string; durationMs?: number; lastSeen: string; buildNumber: string; buildUrl?: string };
type Dashboard = { summary: Summary; pipelines: Pipeline[]; builds: Build[]; timeseries: Point[]; failures: Failure[]; tests: Test[] };

async function getJson<T>(fetch: typeof window.fetch, path: string): Promise<T> {
  const response = await fetch(path);
  const body = await response.json();
  if (!response.ok) throw new Error(body.error ?? `Request failed (${response.status})`);
  return body as T;
}

function TrendChart({ points }: { points: Point[] }) {
  const theme = useTheme();
  if (!points.length) return <Typography>No test results collected for this period.</Typography>;
  const width = 760, height = 220, pad = 28;
  const max = Math.max(1, ...points.map(x => x.passedTests + x.failedTests + x.ignoredTests));
  const x = (i: number) => pad + i * (width - 2 * pad) / Math.max(1, points.length - 1);
  const y = (n: number) => height - pad - n * (height - 2 * pad) / max;
  const path = (pick: (point: Point) => number) => points.map((point, i) => `${i ? 'L' : 'M'} ${x(i)} ${y(pick(point))}`).join(' ');
  return <svg role="img" aria-label="Test execution trend for the last seven days" viewBox={`0 0 ${width} ${height}`} style={{ width: '100%', maxHeight: 260 }}>
    <path d={path(p => p.passedTests)} fill="none" stroke="#2e7d32" strokeWidth="3" />
    <path d={path(p => p.failedTests)} fill="none" stroke="#d32f2f" strokeWidth="3" />
    <path d={path(p => p.ignoredTests)} fill="none" stroke="#ed6c02" strokeWidth="2" />
    {points.map((p, i) => <text key={p.timestamp} x={x(i)} y={height - 5} fontSize="10" textAnchor="middle" fill={theme.palette.text.secondary}>{new Date(p.timestamp).toLocaleDateString()}</text>)}
  </svg>;
}

export function TeamCityStatsPage() {
  const fetchApi = useApi(fetchApiRef);
  const [data, setData] = useState<Dashboard>();
  const [error, setError] = useState<string>();
  useEffect(() => {
    let active = true;
    Promise.all([
      getJson<Summary>(fetchApi.fetch.bind(fetchApi), '/api/e2e-analytics/summary?hours=24'),
      getJson<Pipeline[]>(fetchApi.fetch.bind(fetchApi), '/api/e2e-analytics/pipelines?hours=168'),
      getJson<Build[]>(fetchApi.fetch.bind(fetchApi), '/api/e2e-analytics/builds?hours=168&limit=50'),
      getJson<Point[]>(fetchApi.fetch.bind(fetchApi), '/api/e2e-analytics/timeseries?hours=168'),
      getJson<Failure[]>(fetchApi.fetch.bind(fetchApi), '/api/e2e-analytics/failures?hours=168&limit=100'),
      getJson<Test[]>(fetchApi.fetch.bind(fetchApi), '/api/e2e-analytics/tests?hours=720&limit=1000'),
    ]).then(([summary, pipelines, builds, timeseries, failures, tests]) => {
      if (active) setData({ summary, pipelines, builds, timeseries, failures, tests });
    }).catch(e => { if (active) setError(e instanceof Error ? e.message : 'Analytics request failed'); });
    return () => { active = false; };
  }, [fetchApi]);

  const buildColumns = [
    { title: 'Pipeline', field: 'buildConfigurationId' as const }, { title: 'Build', field: 'buildNumber' as const },
    { title: 'Status', field: 'buildStatus' as const }, { title: 'Finished', render: (r: Build) => new Date(r.finishedAt).toLocaleString() },
    { title: 'Tests', render: (r: Build) => `${r.passedTests} passed · ${r.failedTests} failed · ${r.ignoredTests} ignored` },
    { title: 'TeamCity', render: (r: Build) => r.buildUrl ? <a href={r.buildUrl} target="_blank" rel="noreferrer">Open build</a> : '—' },
  ];
  const pipelineColumns = [
    { title: 'Build configuration', field: 'configurationId' as const }, { title: 'Builds', field: 'totalBuilds' as const },
    { title: 'Test pass rate', render: (r: Pipeline) => `${r.testPassRate}%` }, { title: 'Failed tests', field: 'failedTestCount' as const },
    { title: 'Latest build', render: (r: Pipeline) => r.latestBuild?.buildUrl ? <a href={r.latestBuild.buildUrl} target="_blank" rel="noreferrer">#{r.latestBuild.buildNumber} · {r.latestBuild.buildStatus}</a> : r.latestBuild ? `#${r.latestBuild.buildNumber} · ${r.latestBuild.buildStatus}` : '—' },
  ];
  const testColumns = [
    { title: 'Test', field: 'testName' as const },
    { title: 'Pipeline', field: 'configurationId' as const },
    { title: 'Latest result', field: 'status' as const },
    { title: 'Last seen', render: (r: Test) => new Date(r.lastSeen).toLocaleString() },
    { title: 'Runs', field: 'executionCount' as const },
    { title: 'Failures', field: 'failureCount' as const },
    { title: 'Latest build', render: (r: Test) => r.buildUrl ? <a href={r.buildUrl} target="_blank" rel="noreferrer">#{r.buildNumber}</a> : r.buildNumber },
  ];
  const failureColumns = [
    { title: 'Test', field: 'testName' as const }, { title: 'Pipeline', field: 'configurationId' as const }, { title: 'Failures', field: 'failureCount' as const },
    { title: 'Build', render: (r: Failure) => r.buildUrl ? <a href={r.buildUrl} target="_blank" rel="noreferrer">#{r.buildNumber}</a> : r.buildNumber },
    { title: 'Duration', render: (r: Failure) => r.durationMs == null ? '—' : `${r.durationMs} ms` },
  ];

  return <Page themeId="tool">
    <Header title="E2E Analytics" subtitle="Automated test results collected from TeamCity" />
    <Content>
      {!data && !error && <Progress />}
      {error && <WarningPanel title="Could not load E2E analytics" message={error} />}
      {data && <>
        <Typography variant="subtitle1" gutterBottom>Summary · last 24 hours</Typography>
        <Grid container spacing={2}>
          {[
            ['Total builds', data.summary.totalBuilds], ['Test executions', data.summary.totalTestExecutions],
            ['Passed tests', data.summary.passedTests], ['Failed tests', data.summary.failedTests],
            ['Test pass rate', `${data.summary.testPassRate}%`],
          ].map(([label, value]) => <Grid item xs={12} sm={6} md key={label}><InfoCard title={String(label)}><Typography variant="h3">{value}</Typography></InfoCard></Grid>)}
        </Grid>
        <InfoCard title="Test history · last seven days" subheader="Hourly buckets for the last 48 hours; daily buckets for the rest of the week">
          <TrendChart points={data.timeseries} />
          <Typography variant="caption">Passed (green) · Failed (red) · Ignored (orange)</Typography>
        </InfoCard>
        <InfoCard title="Pipeline overview"><Table options={{ paging: false, search: false }} columns={pipelineColumns} data={data.pipelines} /></InfoCard>
        <InfoCard title="Recent builds · last seven days"><Table options={{ paging: true, pageSize: 10, search: false }} columns={buildColumns} data={data.builds} /></InfoCard>
        <InfoCard title="E2E tests - last 30 days" subheader="Search by test name or pipeline. Tests no longer seen in recent builds remain visible with their last-seen time.">
          <Table options={{ paging: true, pageSize: 20, search: true }} columns={testColumns} data={data.tests} />
        </InfoCard>
        <InfoCard title="Failed test executions · last seven days"><Table options={{ paging: true, pageSize: 10, search: false }} columns={failureColumns} data={data.failures} /></InfoCard>
      </>}
    </Content>
  </Page>;
}
