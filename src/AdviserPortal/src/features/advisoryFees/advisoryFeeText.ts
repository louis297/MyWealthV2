/** adviser-portal-advisory-fees Messages: the line of the Advisory fees tab. */
export const advisoryTabLine =
  "Rates are per year, on the value of each Custodial account, cash included. Each day is charged at the schedule in effect on that day. External accounts are not charged.";

/** FA7, FA9: a row in effect. */
export const advisoryInEffectMessage =
  "This schedule has reached its first day, so it can't be changed. Add a new schedule with a later date instead.";

/** FA11: the help of the effective-from field. */
export const advisoryUtcDaysHelp =
  "Dates are UTC days. A schedule from 1 Dec is used for the value of each account at the end of 1 Dec (UTC) and of every day after it. From that day on it cannot be changed.";

/** FA11: the sentence under the form. */
export const advisoryChargedFromLine =
  "Accounts are charged from this date. The fee of a month is taken from the account's cash early in the next month. To stop charging, add a schedule with one band at 0%.";

/** FA8: a stale rowVersion. */
export const staleScheduleMessage = "Someone else changed this schedule. Reload to see the latest version.";

/** FA15, FA16: the note above the runs and on a run page. */
export const advisoryRunsNote =
  "The daily run works out each day two days later, when the value of that day is stored. The run of the 2nd bills the month before. Every run collects what is unpaid from cash that is not reserved.";

/** FA17: the sentence of a 403 on the runs. */
export const advisoryRunsForbidden = "Only a firm administrator can see advisory fee runs.";
