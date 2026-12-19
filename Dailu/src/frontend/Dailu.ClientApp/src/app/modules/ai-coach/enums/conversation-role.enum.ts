import { ValueOf } from '@shared/lib/types/value-of.type';

/** Mirrors `AiCoach.Domain.Enums.ConversationRole`. The API never returns `Summary` (3). */
export const conversationRoles = {
  user: 1,
  assistant: 2,
} as const;

export type ConversationRole = ValueOf<typeof conversationRoles>;
