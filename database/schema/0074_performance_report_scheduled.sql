-- docs/features/report-schedule-period.md R13, §6: the Performance Report can be scheduled, by a schedule period.
-- Only a row that still reads ["manual"] is changed: a row a SystemAdmin has changed is left as it is.
UPDATE [Reports]
SET [AllowedTriggers] = N'["manual","scheduled"]'
WHERE [Code] = N'customer-performance'
  AND [AllowedTriggers] = N'["manual"]';
