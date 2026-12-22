import { InsightModel } from '@ai-coach/models/insight.model';

export interface GetInsightsResponseModel {
  /** Finished insights only, newest first. */
  insights: InsightModel[];
  /** Earlier ones exist after the last one. */
  hasMore: boolean;
}
