import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  effect,
  ElementRef,
  inject,
  Injector,
  input,
  output,
} from '@angular/core';
import { toolLabel } from '@ai-coach/lib/coach-labels';
import { ChatItem } from '@ai-coach/models/chat-item.model';
import { ChatBubble } from '@ai-coach/ui/chat-bubble/chat-bubble';
import { ToolStatus } from '@ai-coach/ui/tool-status/tool-status';

/** Distance from an edge (px) that still counts as "at" it. */
const EDGE = 80;

/**
 * The scrolling message list (Figma `123:7144` "thread"). Messages sit at the bottom like any
 * chat; new text keeps the view pinned there unless the user scrolled up to read. Scrolling to the
 * top asks for older messages and keeps the view where it was once they're prepended.
 */
@Component({
  selector: 'app-chat-thread',
  imports: [ChatBubble, ToolStatus],
  templateUrl: './chat-thread.html',
  styleUrl: './chat-thread.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(scroll)': 'onScroll()' },
})
export class ChatThread {
  private readonly _host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly _injector = inject(Injector);

  public readonly $items = input.required<readonly ChatItem[]>({ alias: 'items' });
  public readonly $loading = input(false, { alias: 'loading' });
  public readonly $loadingOlder = input(false, { alias: 'loadingOlder' });
  public readonly $hasMore = input(false, { alias: 'hasMore' });

  public readonly loadOlder = output<void>();
  public readonly retry = output<string>();

  protected readonly toolLabel = toolLabel;

  private _pinnedToBottom = true;
  /** `scrollHeight - scrollTop` when older messages were requested; restored after they render. */
  private _restoreFromBottom: number | null = null;
  private _firstId: string | null = null;

  constructor() {
    effect(() => {
      const items = this.$items();
      const firstId = items[0]?.id ?? null;
      if (items.length === 0) {
        this._pinnedToBottom = true; // a new / other chat starts at the bottom
        this._restoreFromBottom = null;
      }
      // The first message changed but the list didn't empty: an older page was put in front.
      const prepended = this._firstId !== null && firstId !== this._firstId && this._restoreFromBottom !== null;
      this._firstId = firstId;

      afterNextRender(
        () => {
          const el = this._host.nativeElement;
          if (prepended && this._restoreFromBottom !== null) {
            el.scrollTop = el.scrollHeight - this._restoreFromBottom;
            this._restoreFromBottom = null;
          } else if (this._pinnedToBottom) {
            el.scrollTop = el.scrollHeight;
          }
        },
        { injector: this._injector },
      );
    });
  }

  protected onScroll(): void {
    const el = this._host.nativeElement;
    this._pinnedToBottom = el.scrollHeight - el.scrollTop - el.clientHeight < EDGE;

    if (el.scrollTop < EDGE && this.$hasMore() && !this.$loadingOlder()) {
      // Overwritten on every request, so a failed one leaves nothing stale behind.
      this._restoreFromBottom = el.scrollHeight - el.scrollTop;
      this.loadOlder.emit();
    }
  }
}
