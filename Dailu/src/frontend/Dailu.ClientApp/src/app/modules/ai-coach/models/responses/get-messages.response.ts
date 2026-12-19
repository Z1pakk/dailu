import { MessageModel } from '@ai-coach/models/message.model';

export interface GetMessagesResponseModel {
  /** Oldest first. */
  messages: MessageModel[];
  /** Older messages exist before the first one. */
  hasMore: boolean;
}
