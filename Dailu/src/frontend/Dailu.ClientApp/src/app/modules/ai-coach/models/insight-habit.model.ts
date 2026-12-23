/** How one habit went in an insight's period, as it was when the insight was written. */
export interface InsightHabitModel {
  habitId: string;
  name: string;
  /** How many times it was due; 0 when it has no weekly plan (monthly habits). */
  planned: number;
  /** Completed days. */
  done: number;
  /** Completed days in the period before. */
  doneBefore: number;
  /** Weekdays with at least one entry; 0 = Sunday, like `Date.getDay()`. */
  loggedDays: number[];
}
