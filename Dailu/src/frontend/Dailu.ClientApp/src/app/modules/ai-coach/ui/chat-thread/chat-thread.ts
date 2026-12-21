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
 * The message list (Figma `123:7144` "thread"). Messages sit at the bottom like any chat; new
 * text keeps the view pinned there unless the user scrolled up to read. Scrolling to the top asks
 * for older messages and keeps the view where it was once they're prepended.
 *
 * Scrolls itself by default (the floating overlay). With `pageScroll` it grows with its messages
 * and the window scrolls instead (the coach page): "bottom" is then the bottom of the page.
 */
@Component({
  selector: 'app-chat-thread',
  imports: [ChatBubble, ToolStatus],
  templateUrl: './chat-thread.html',
  styleUrl: './chat-thread.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class.is-page-scroll]': '$pageScroll()',
    '(scroll)': 'onScroll()',
    '(window:scroll)': 'onWindowScroll()',
  },
})
export class ChatThread {
  private readonly _host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly _injector = inject(Injector);

  public readonly $items = input.required<readonly ChatItem[]>({ alias: 'items' });
  public readonly $loading = input(false, { alias: 'loading' });
  public readonly $loadingOlder = input(false, { alias: 'loadingOlder' });
  public readonly $hasMore = input(false, { alias: 'hasMore' });
  public readonly $pageScroll = input(false, { alias: 'pageScroll' });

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
          const scroller = this.scroller();
          if (prepended && this._restoreFromBottom !== null) {
            scroller.scrollTop = scroller.scrollHeight - this._restoreFromBottom;
            this._restoreFromBottom = null;
          } else if (this._pinnedToBottom) {
            scroller.scrollTop = scroller.scrollHeight;
          }
        },
        { injector: this._injector },
      );
    });
  }

  protected onScroll(): void {
    if (!this.$pageScroll()) {
      this.afterScroll(this._host.nativeElement.scrollTop);
    }
  }

  protected onWindowScroll(): void {
    if (this.$pageScroll()) {
      // The top of the thread, in page pixels from the top of the viewport (negative = scrolled past).
      this.afterScroll(-this._host.nativeElement.getBoundingClientRect().top);
    }
  }

  /** `distanceFromTop`: how far the top of the messages is scrolled out of view. */
  private afterScroll(distanceFromTop: number): void {
    const scroller = this.scroller();
    this._pinnedToBottom = scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight < EDGE;

    if (distanceFromTop < EDGE && this.$hasMore() && !this.$loadingOlder()) {
      // Overwritten on every request, so a failed one leaves nothing stale behind.
      this._restoreFromBottom = scroller.scrollHeight - scroller.scrollTop;
      this.loadOlder.emit();
    }
  }

  /** What scrolls: the thread itself, or the page. */
  private scroller(): HTMLElement {
    if (this.$pageScroll()) {
      return document.scrollingElement as HTMLElement;
    }
    return this._host.nativeElement;
  }
}
