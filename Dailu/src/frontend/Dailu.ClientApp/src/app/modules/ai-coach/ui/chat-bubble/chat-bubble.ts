import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Button } from 'primeng/button';
import { Tooltip } from 'primeng/tooltip';
import { canRetry, errorText } from '@ai-coach/lib/coach-labels';
import { MarkdownPipe } from '@ai-coach/lib/markdown.pipe';
import { ChatItem } from '@ai-coach/models/chat-item.model';

/**
 * One message (Figma "Chat bubble" `117:5786`): User = ink bubble on the right,
 * Assistant = subtle bubble with the Coach head, Streaming = Assistant + caret.
 */
@Component({
  selector: 'app-chat-bubble',
  imports: [Button, Tooltip, MarkdownPipe],
  templateUrl: './chat-bubble.html',
  styleUrl: './chat-bubble.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class.is-user]': "$item().role === 'user'",
    '[class.is-assistant]': "$item().role === 'assistant'",
  },
})
export class ChatBubble {
  public readonly $item = input.required<ChatItem>({ alias: 'item' });
  public readonly retry = output<void>();

  protected readonly $errorText = computed(() => errorText(this.$item().errorCode));
  protected readonly $canRetry = computed(() => canRetry(this.$item().errorCode));
}
