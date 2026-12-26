-- Removes only the clearly labeled synthetic history rows.
DELETE FROM TestBuilds WHERE BuildConfigurationId = N'SYNTHETIC_HISTORY';
