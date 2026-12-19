import { ConversationRole } from '@ai-coach/enums/conversation-role.enum';
import { MessageErrorCode } from '@ai-coach/enums/message-error-code.enum';
import { MessageStatus } from '@ai-coach/enums/message-status.enum';

/** A saved message (`GET /ai-coach/conversations/{id}/messages`). Never has the server's ErrorDetail. */
export interface MessageModel {
  id: string;
  role: ConversationRole;
  content: string;
  status: MessageStatus;
  errorCode: MessageErrorCode | null;
  createdAtUtc: string;
}
