-- Clearly labeled synthetic chart data; builds are placed 1.5 to 6.5 days ago.
-- Safe to run repeatedly because the synthetic configuration rows are replaced.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DELETE FROM TestBuilds WHERE BuildConfigurationId = N'SYNTHETIC_HISTORY';

DECLARE @History TABLE (DayOffset int NOT NULL, Passed int NOT NULL, Failed int NOT NULL);
INSERT INTO @History (DayOffset, Passed, Failed)
VALUES (1, 6, 0), (2, 5, 1), (3, 4, 2), (4, 6, 0), (5, 5, 1), (6, 6, 0);

INSERT INTO TestBuilds
    (TeamCityBuildId, BuildConfigurationId, BuildNumber, BuildStatus, StartedAt, FinishedAt,
     BuildUrl, TotalTests, PassedTests, FailedTests, IgnoredTests, MutedTests)
SELECT -9000 - DayOffset,
       N'SYNTHETIC_HISTORY',
       CONCAT(N'sample-day-', DayOffset),
       CASE WHEN Failed = 0 THEN N'SUCCESS' ELSE N'FAILURE' END,
       DATEADD(minute, -2, FinishedAt),
       FinishedAt,
       NULL,
       6,
       Passed,
       Failed,
       0,
       0
FROM (
    SELECT *, DATEADD(hour, -12, DATEADD(day, -DayOffset, SYSUTCDATETIME())) AS FinishedAt
    FROM @History
) AS history;

;WITH TestNumbers AS (
    SELECT n FROM (VALUES (1), (2), (3), (4), (5), (6)) AS numbers(n)
)
INSERT INTO TestExecutions
    (TeamCityTestOccurrenceId, TeamCityBuildId, TestName, Status, DurationMs)
SELECT CONCAT(N'synthetic-', -9000 - history.DayOffset, N'-', tests.n),
       -9000 - history.DayOffset,
       CONCAT(N'Synthetic historical check ', tests.n),
       CASE WHEN tests.n <= history.Passed THEN N'SUCCESS' ELSE N'FAILURE' END,
       12 + tests.n * 7
FROM @History AS history
CROSS JOIN TestNumbers AS tests;

COMMIT TRANSACTION;
