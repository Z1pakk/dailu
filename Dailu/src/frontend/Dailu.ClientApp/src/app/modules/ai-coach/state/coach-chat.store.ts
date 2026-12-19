import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { finalize, Subscription } from 'rxjs';
import { AiCoachApi } from '@ai-coach/api/ai-coach.api';
import { messageErrorCodes } from '@ai-coach/enums/message-error-code.enum';
import { toChatItem } from '@ai-coach/lib/coach-labels';
import { oldestSavedId, prependOlder } from '@ai-coach/lib/message-pages';
import { ChatItem } from '@ai-coach/models/chat-item.model';
import { CoachStreamEvent } from '@ai-coach/models/coach-stream-event.model';
import { ConversationModel } from '@ai-coach/models/conversation.model';

const TITLE_MAX_LENGTH = 80; // ConversationEntity.TitleMaxLength

let localIds = 0;
const localId = (): string => `local-${++localIds}`;

/**
 * State of the coach chat page. A root service, not the component: the first send creates the
 * conversation and moves the URL from `/coach` to `/coach/:id`, and the reply that just started
 * streaming must survive that.
 */
@Injectable({
  providedIn: 'root',
})
export class CoachChatStore {
  private readonly _api = inject(AiCoachApi);
  private readonly _router = inject(Router);

  private readonly _conversations = signal<ConversationModel[]>([]);
  private readonly _activeId = signal<string | null>(null);
  private readonly _items = signal<ChatItem[]>([]);
  private readonly _hasMore = signal(false);
  private readonly _loadingThread = signal(false);
  private readonly _loadingOlder = signal(false);
  private readonly _busy = signal(false); // creating the chat or streaming a reply
  private _stream: Subscription | null = null;

  public readonly $conversations = this._conversations.asReadonly();
  public readonly $activeId = this._activeId.asReadonly();
  public readonly $items = this._items.asReadonly();
  public readonly $hasMore = this._hasMore.asReadonly();
  public readonly $loadingThread = this._loadingThread.asReadonly();
  public readonly $loadingOlder = this._loadingOlder.asReadonly();
  public readonly $busy = this._busy.asReadonly();

  public readonly $activeConversation = computed(
    () => this._conversations().find((c) => c.id === this._activeId()) ?? null,
  );

  public loadConversations(): void {
    this._api.getConversations().subscribe((list) => this._conversations.set(list));
  }

  /** Shows a chat (`null` = the empty "new chat" screen). Leaving a chat stops its reply. */
  public open(conversationId: string | null): void {
    if (conversationId === this._activeId()) {
      return; // e.g. the URL caught up after the first send: keep the stream going
    }

    this.stop();
    this._activeId.set(conversationId);
    this._items.set([]);
    this._hasMore.set(false);

    if (!conversationId) {
      return;
    }

    this._loadingThread.set(true);
    this._api
      .getMessages(conversationId)
      .pipe(finalize(() => this._loadingThread.set(false)))
      .subscribe({
        next: (page) => {
          if (this._activeId() !== conversationId) {
            return; // the user moved on meanwhile
          }
          this._items.set(page.messages.map(toChatItem));
          this._hasMore.set(page.hasMore);
        },
        // Not found / not yours (the interceptor shows why): back to a new chat.
        error: () => void this._router.navigate(['/app/coach'], { replaceUrl: true }),
      });
  }

  /** Loads the next older page in front of the thread. Resolves once it's in `$items`. */
  public loadOlder(): Promise<void> {
    const conversationId = this._activeId();
    const before = oldestSavedId(this._items());
    if (!conversationId || !before || !this._hasMore() || this._loadingOlder()) {
      return Promise.resolve();
    }

    this._loadingOlder.set(true);
    return new Promise((resolve) => {
      this._api
        .getMessages(conversationId, before)
        .pipe(
          finalize(() => {
            this._loadingOlder.set(false);
            resolve();
          }),
        )
        .subscribe((page) => {
          if (this._activeId() !== conversationId) {
            return;
          }
          this._items.update((loaded) => prependOlder(loaded, page.messages.map(toChatItem)));
          this._hasMore.set(page.hasMore);
        });
    });
  }

  /** Sends a message. The first one in a new chat creates the conversation first. */
  public send(raw: string): void {
    const text = raw.trim();
    if (!text || this._busy()) {
      return;
    }

    const conversationId = this._activeId();
    if (conversationId) {
      this.stream(conversationId, text);
      return;
    }

    this._busy.set(true); // no double send while the chat is being created
    this._api.createConversation(text).subscribe({
      next: (id) => {
        this._activeId.set(id);
        this._conversations.update((list) => [
          { id, title: text.slice(0, TITLE_MAX_LENGTH), lastMessageAtUtc: new Date().toISOString() },
          ...list,
        ]);
        // replaceUrl: "Back" shouldn't return to an empty screen.
        void this._router.navigate(['/app/coach', id], { replaceUrl: true });
        this.stream(id, text);
      },
      error: () => this._busy.set(false), // the interceptor shows the error
    });
  }

  /** Sends the user message before a failed reply again. */
  public retry(failedId: string): void {
    const items = this._items();
    const index = items.findIndex((i) => i.id === failedId);
    const question = items
      .slice(0, index)
      .reverse()
      .find((i) => i.role === 'user');
    if (question) {
      this.send(question.text);
    }
  }

  /** Stop: aborts the request (the server saves what it has as Cancelled); the text stays. */
  public stop(): void {
    if (!this._stream) {
      return;
    }

    this._stream.unsubscribe();
    this._stream = null;
    this._items.update((items) =>
      items.map((i) => (i.state === 'streaming' ? { ...i, state: 'cancelled', tool: null } : i)),
    );
    this._busy.set(false);
  }

  /** Leaving the page: stop the reply and forget the open chat, so coming back reloads it. */
  public leave(): void {
    this.stop();
    this._activeId.set(null);
    this._items.set([]);
    this._hasMore.set(false);
  }

  private stream(conversationId: string, text: string): void {
    const replyId = localId();
    this._items.update((items) => [
      ...items,
      // optimistic: the user's bubble and an empty reply show at once
      { id: localId(), saved: false, role: 'user', text, state: 'completed', errorCode: null, tool: null },
      { id: replyId, saved: false, role: 'assistant', text: '', state: 'streaming', errorCode: null, tool: null },
    ]);
    this._busy.set(true);

    this._stream = this._api.streamMessage(conversationId, text).subscribe({
      next: (event) => this.apply(conversationId, replyId, event),
      // 400/404 before streaming, or the connection dropped
      error: () => {
        this.patch(replyId, { state: 'failed', errorCode: messageErrorCodes.unknown, tool: null });
        this.endStream();
      },
      complete: () => {
        // A stream always ends with done or error; this only guards against a cut connection.
        this.patchIf(replyId, (i) => i.state === 'streaming', { state: 'completed', tool: null });
        this.endStream();
      },
    });
  }

  private apply(conversationId: string, replyId: string, event: CoachStreamEvent): void {
    switch (event.type) {
      case 'tool':
        this.patch(replyId, { tool: event.tool });
        break;
      case 'delta':
        this._items.update((items) =>
          items.map((i) => (i.id === replyId ? { ...i, text: i.text + event.text, tool: null } : i)),
        );
        break;
      case 'done':
        this._items.update((items) =>
          items.map((i) =>
            i.id === replyId
              ? { ...i, id: event.messageId, saved: true, state: 'completed', tool: null, text: i.text || '(no answer)' }
              : i,
          ),
        );
        this.bumpConversation(conversationId);
        break;
      case 'error': {
        const failed: Partial<ChatItem> = { state: 'failed', errorCode: event.errorCode, tool: null };
        if (event.messageId) {
          // saved as Failed on the server: take its id so a reload shows the same bubble
          this.patch(replyId, { ...failed, id: event.messageId, saved: true });
          this.bumpConversation(conversationId);
        } else {
          this.patch(replyId, failed); // the reply itself wasn't saved
        }
        break;
      }
    }
  }

  /** The reply moved LastMessageAtUtc: put the chat on top without refetching the list. */
  private bumpConversation(conversationId: string): void {
    this._conversations.update((list) => {
      const current = list.find((c) => c.id === conversationId);
      if (!current) {
        return list;
      }
      const bumped = { ...current, lastMessageAtUtc: new Date().toISOString() };
      return [bumped, ...list.filter((c) => c.id !== conversationId)];
    });
  }

  private endStream(): void {
    this._stream = null;
    this._busy.set(false);
  }

  private patch(id: string, changes: Partial<ChatItem>): void {
    this.patchIf(id, () => true, changes);
  }

  private patchIf(id: string, when: (item: ChatItem) => boolean, changes: Partial<ChatItem>): void {
    this._items.update((items) => items.map((i) => (i.id === id && when(i) ? { ...i, ...changes } : i)));
  }
}
