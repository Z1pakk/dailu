import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, OnInit, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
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
  private readonly _router = inject(Router);
  private readonly _destroyRef = inject(DestroyRef);

  protected readonly store = inject(CoachChatStore);

  constructor() {
    // Store -> URL: the first send creates the chat (`/coach` -> `/coach/:id`), a chat that can't
    // be loaded falls back to a new one (`/coach/:id` -> `/coach`). replaceUrl: "Back" shouldn't
    // return to an empty or broken screen.
    effect(() => {
      const activeId = this.store.$activeId();
      const urlId = untracked(() => this._route.snapshot.paramMap.get('conversationId'));
      if (activeId === urlId) {
        return;
      }

      if (activeId) {
        void this._router.navigate(['/app/coach', activeId], { replaceUrl: true });
      } else {
        void this._router.navigate(['/app/coach'], { replaceUrl: true });
      }
    });
  }

  public ngOnInit(): void {
    this.store.loadConversations();

    // URL -> store. Both routes use this component, so moving between chats reuses it: follow the
    // param. No cleanup on leave: the chat stays open in the store for the floating overlay.
    this._route.paramMap
      .pipe(
        map((params) => params.get('conversationId')),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe((id) => this.store.open(id));
  }
}
