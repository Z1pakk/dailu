/** What an insight says about one habit. */
export interface InsightHabitModel {
  habitId: string;
  /** As it was when the insight was written. */
  name: string;
  text: string;
}
