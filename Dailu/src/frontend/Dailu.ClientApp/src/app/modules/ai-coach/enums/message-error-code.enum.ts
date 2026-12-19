import { ValueOf } from '@shared/lib/types/value-of.type';

/** Mirrors `AiCoach.Domain.Enums.MessageErrorCode` (serialized as a number). */
export const messageErrorCodes = {
  providerUnavailable: 1, // 5xx, timeout, connection refused
  rateLimited: 2, // 429
  contentFiltered: 3, // the provider's safety filter cut the reply
  blocked: 4, // our own guardrail refused (phase 6)
  unknown: 99,
} as const;

export type MessageErrorCode = ValueOf<typeof messageErrorCodes>;
