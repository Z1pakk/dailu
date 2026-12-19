import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { conversationTime } from '@ai-coach/lib/coach-labels';
import { ConversationModel } from '@ai-coach/models/conversation.model';

/** Left card of the coach page (Figma `123:7043` "card / conversations"). */
@Component({
  selector: 'app-conversation-list',
  imports: [RouterLink, ButtonDirective],
  templateUrl: './conversation-list.html',
  styleUrl: './conversation-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConversationList {
  public readonly $conversations = input.required<readonly ConversationModel[]>({ alias: 'conversations' });
  public readonly $activeId = input<string | null>(null, { alias: 'activeId' });

  protected readonly conversationTime = conversationTime;
}
