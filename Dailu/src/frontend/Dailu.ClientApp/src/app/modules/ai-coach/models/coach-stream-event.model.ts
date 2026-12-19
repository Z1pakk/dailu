import { MessageErrorCode } from '@ai-coach/enums/message-error-code.enum';

/**
 * One SSE event of `POST /ai-coach/conversations/{id}/messages`.
 * A stream ends with exactly one `done` or `error`, never both.
 */
export type CoachStreamEvent =
  | { type: 'tool'; tool: string } // the model called a tool: show a status line
  | { type: 'delta'; text: string } // the next piece of the reply
  | { type: 'done'; messageId: string } // reply finished and saved
  // reply failed; no messageId when the reply itself couldn't be saved
  | { type: 'error'; messageId?: string | null; errorCode: MessageErrorCode | null };
