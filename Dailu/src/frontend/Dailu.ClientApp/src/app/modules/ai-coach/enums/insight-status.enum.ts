import { ValueOf } from '@shared/lib/types/value-of.type';

/** Mirrors `AiCoach.Domain.Enums.InsightStatus` (serialized as a number). */
export const insightStatuses = {
  pending: 0, // being written in the background
  ready: 1,
  noData: 2, // nothing was logged in that period
  failed: 3,
} as const;

export type InsightStatus = ValueOf<typeof insightStatuses>;
