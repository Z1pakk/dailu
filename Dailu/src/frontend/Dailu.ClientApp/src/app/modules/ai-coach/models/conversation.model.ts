/** One row of the chat list (`GET /ai-coach/conversations`). */
export interface ConversationModel {
  id: string;
  title: string;
  lastMessageAtUtc: string;
}
