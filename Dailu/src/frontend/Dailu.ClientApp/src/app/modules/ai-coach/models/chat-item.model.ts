import { MessageErrorCode } from '@ai-coach/enums/message-error-code.enum';

export type ChatItemState = 'streaming' | 'completed' | 'cancelled' | 'failed';

/**
 * One bubble on screen: a saved message, or one still on its way (optimistic user text, the
 * reply being streamed). `saved` is false until the server gives it a real id.
 */
export interface ChatItem {
  id: string;
  saved: boolean;
  role: 'user' | 'assistant';
  text: string;
  state: ChatItemState;
  errorCode: MessageErrorCode | null;
  /** The tool the coach is calling right now (streaming replies only). */
  tool: string | null;
}
