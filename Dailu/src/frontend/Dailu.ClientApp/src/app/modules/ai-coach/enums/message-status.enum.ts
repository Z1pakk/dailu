import { ValueOf } from '@shared/lib/types/value-of.type';

/** Mirrors `AiCoach.Domain.Enums.MessageStatus` (serialized as a number). */
export const messageStatuses = {
  completed: 1,
  cancelled: 2, // the user stopped the stream or closed the tab
  failed: 3, // the provider threw midway, or its safety filter cut the reply
} as const;

export type MessageStatus = ValueOf<typeof messageStatuses>;
