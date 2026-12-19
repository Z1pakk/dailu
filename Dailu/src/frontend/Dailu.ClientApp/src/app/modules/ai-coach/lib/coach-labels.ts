import { format, isThisYear, isToday, isYesterday } from 'date-fns';
import { conversationRoles } from '@ai-coach/enums/conversation-role.enum';
import { MessageErrorCode, messageErrorCodes } from '@ai-coach/enums/message-error-code.enum';
import { messageStatuses } from '@ai-coach/enums/message-status.enum';
import { ChatItem, ChatItemState } from '@ai-coach/models/chat-item.model';
import { MessageModel } from '@ai-coach/models/message.model';

/** Status line per tool (Figma "Tool status" notes; get_habit_stats from the guide). */
const TOOL_LABELS: Record<string, string> = {
  get_habits: 'Checking your habits…',
  get_habit_stats: 'Checking your stats…',
  get_entries: 'Checking your entries…',
  search_notes: 'Searching your notes…',
};

export function toolLabel(tool: string): string {
  return TOOL_LABELS[tool] ?? 'Thinking…';
}

/** The page owns the wording: the API only sends a code. */
export function errorText(code: MessageErrorCode | null): string {
  if (code === messageErrorCodes.rateLimited) {
    return 'The coach is busy. Try again in a minute.';
  }
  if (code === messageErrorCodes.contentFiltered) {
    return "The coach can't answer that.";
  }
  return 'The coach is unavailable right now. Please try again.';
}

/** A filtered message would be filtered again, so it gets no retry button. */
export function canRetry(code: MessageErrorCode | null): boolean {
  return code !== messageErrorCodes.contentFiltered;
}

/** Chat list time (Figma): "Today · 16:10", "Yesterday", "2 Nov", or "2 Nov 2025" for older years. */
export function conversationTime(utc: string): string {
  const date = new Date(utc);
  if (isToday(date)) {
    return `Today · ${format(date, 'HH:mm')}`;
  }
  if (isYesterday(date)) {
    return 'Yesterday';
  }
  if (isThisYear(date)) {
    return format(date, 'd MMM');
  }
  return format(date, 'd MMM yyyy');
}

const STATES: Record<number, ChatItemState> = {
  [messageStatuses.completed]: 'completed',
  [messageStatuses.cancelled]: 'cancelled',
  [messageStatuses.failed]: 'failed',
};

/** A saved message as a bubble. Reloaded history follows the same rules as a live reply. */
export function toChatItem(message: MessageModel): ChatItem {
  return {
    id: message.id,
    saved: true,
    role: message.role === conversationRoles.user ? 'user' : 'assistant',
    text: message.content,
    state: STATES[message.status] ?? 'completed',
    errorCode: message.errorCode,
    tool: null,
  };
}
