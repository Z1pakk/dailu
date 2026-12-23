import { InsightPeriod } from '@ai-coach/enums/insight-period.enum';
import { InsightStatus } from '@ai-coach/enums/insight-status.enum';

/** One AI-written look back at a finished period (`GET /ai-coach/insights…`). */
export interface InsightModel {
  period: InsightPeriod;
  /** First day of the period, `yyyy-MM-dd`; a Monday when weekly. */
  periodStart: string;
  status: InsightStatus;
  /** Set only when ready. */
  title: string | null;
  body: string | null;
  /** The habit the tip is about; null when it's general. */
  habitId: string | null;
  /** The numbers of each habit were saved with it (`GET …/{periodStart}/habits`). */
  hasHabits: boolean;
}
