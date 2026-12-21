import { afterNextRender, ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';
import { Button } from 'primeng/button';
import { Tooltip } from 'primeng/tooltip';
import { CoachChatStore } from '@ai-coach/state/coach-chat.store';
import { CoachOverlayService } from '@ai-coach/state/coach-overlay.service';
import { ChatInput } from '@ai-coach/ui/chat-input/chat-input';
import { ChatThread } from '@ai-coach/ui/chat-thread/chat-thread';

/**
 * Floating coach chat over any page, opened by the floating coach button. Shares the chat with the
 * coach page through CoachChatStore, so "All chats" opens the same chat there, reply and all.
 * Closing it only hides it: a reply that is streaming keeps going.
 */
@Component({
  selector: 'app-coach-overlay',
  imports: [ChatThread, ChatInput, Button, Tooltip],
  templateUrl: './coach-overlay.html',
  styleUrl: './coach-overlay.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    role: 'dialog',
    'aria-label': 'Chat with the coach',
    tabindex: '-1',
    '(keydown.escape)': 'close()',
  },
})
export class CoachOverlay {
  private readonly _router = inject(Router);
  private readonly _overlay = inject(CoachOverlayService);
  private readonly _host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly store = inject(CoachChatStore);

  constructor() {
    // The title comes from the chat list; refresh it each time the overlay opens.
    this.store.loadConversations();

    // Focus the panel so Esc works and screen readers land in the chat.
    afterNextRender(() => this._host.nativeElement.focus());

    // The coach page is the full version of this chat: never show both.
    this._router.events
      .pipe(
        filter((event): event is NavigationEnd => event instanceof NavigationEnd),
        filter((event) => event.urlAfterRedirects.startsWith('/app/coach')),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe(() => this.close());
  }

  protected newChat(): void {
    this.store.open(null);
  }

  protected openAllChats(): void {
    const id = this.store.$activeId();
    if (id) {
      void this._router.navigate(['/app/coach', id]);
    } else {
      void this._router.navigate(['/app/coach']);
    }
    this.close();
  }

  protected close(): void {
    this._overlay.close();
  }
}
