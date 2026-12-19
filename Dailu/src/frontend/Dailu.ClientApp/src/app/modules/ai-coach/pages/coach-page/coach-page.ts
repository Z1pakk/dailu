import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { map } from 'rxjs';
import { Button } from 'primeng/button';
import { Tooltip } from 'primeng/tooltip';
import { PageHeader } from '@layout/page-header/page-header';
import { CoachChatStore } from '@ai-coach/state/coach-chat.store';
import { ChatInput } from '@ai-coach/ui/chat-input/chat-input';
import { ChatThread } from '@ai-coach/ui/chat-thread/chat-thread';
import { ConversationList } from '@ai-coach/ui/conversation-list/conversation-list';

/** Coach chat (Figma `123:6843` light / `123:7216` dark). `/app/coach` = new chat, `/app/coach/:id` = a chat. */
@Component({
  selector: 'app-coach-page',
  imports: [PageHeader, ConversationList, ChatThread, ChatInput, Button, Tooltip],
  templateUrl: './coach-page.html',
  styleUrl: './coach-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CoachPage implements OnInit {
  private readonly _route = inject(ActivatedRoute);
  private readonly _destroyRef = inject(DestroyRef);

  protected readonly store = inject(CoachChatStore);

  public ngOnInit(): void {
    this.store.loadConversations();

    // Both routes use this component, so moving between chats reuses it: follow the param.
    this._route.paramMap
      .pipe(
        map((params) => params.get('conversationId')),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe((id) => this.store.open(id));

    this._destroyRef.onDestroy(() => this.store.leave());
  }
}
