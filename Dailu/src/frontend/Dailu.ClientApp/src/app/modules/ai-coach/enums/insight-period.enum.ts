import { ValueOf } from '@shared/lib/types/value-of.type';

/** Mirrors `AiCoach.Domain.Enums.InsightPeriod` (serialized as a number). */
export const insightPeriods = {
  weekly: 1,
} as const;

export type InsightPeriod = ValueOf<typeof insightPeriods>;
