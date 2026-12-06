import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { map } from 'rxjs/operators';
import { IconField } from 'primeng/iconfield';
import { InputIcon } from 'primeng/inputicon';
import { InputText } from 'primeng/inputtext';
import { SearchApi } from '@search/api/search.api';
import { SearchHitModel } from '@search/models/search-hit.model';
import {
  flattenGroups,
  groupHits,
  hitLink,
  hitShortMeta,
  hitTitleSegments,
  isSearchable,
  normalizeQuery,
  typeIcon,
} from '@search/lib/search-hits';
import { IDLE_RESULTS, searchResults } from '@search/lib/search-results';
import { SearchHighlight } from '@search/ui/search-highlight/search-highlight';

/** The popover is a preview: a few best hits, the rest on /app/search. */
const POPOVER_TAKE = 5;

/**
 * Top-bar search with a results popover (Figma "App · Search · Popover").
 * ↑/↓ move, Enter opens the active hit (or "Show all"), Esc closes, ⌘K / Ctrl+K focuses.
 */
@Component({
  selector: 'app-global-search',
  imports: [FormsModule, IconField, InputIcon, InputText, SearchHighlight],
  templateUrl: './global-search.html',
  styleUrl: './global-search.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(document:keydown)': 'onDocumentKeydown($event)',
    '(document:pointerdown)': 'onDocumentPointerDown($event)',
  },
})
export class GlobalSearch {
  private readonly _api = inject(SearchApi);
  private readonly _router = inject(Router);
  private readonly _host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly _input = viewChild.required<ElementRef<HTMLInputElement>>('input');

  public readonly $placeholder = input('Search habits, tags, notes…', { alias: 'placeholder' });

  protected readonly listId = 'global-search-list';
  protected readonly typeIcon = typeIcon;
  protected readonly hitShortMeta = hitShortMeta;

  protected readonly $query = signal('');
  protected readonly $open = signal(false);

  protected readonly $results = toSignal(
    searchResults(toObservable(this.$query), (q) =>
      this._api.search(q, POPOVER_TAKE).pipe(map((r) => r.items)),
    ),
    { initialValue: IDLE_RESULTS },
  );

  protected readonly $groups = computed(() => groupHits(this.$results().hits));
  private readonly _$flat = computed(() => flattenGroups(this.$groups()));

  /** Index into the flat hit list; `hits.length` = the "Show all" row. New results select the first hit. */
  protected readonly $activeIndex = linkedSignal<number>(() => (this._$flat().length ? 0 : -1));

  protected readonly $showPopover = computed(() => this.$open() && isSearchable(this.$query()));
  protected readonly $showAllIndex = computed(() => this._$flat().length);

  protected titleSegments(hit: SearchHitModel) {
    return hitTitleSegments(hit, this.$results().query);
  }

  protected indexOf(hit: SearchHitModel): number {
    return this._$flat().indexOf(hit);
  }

  protected optionId(index: number): string {
    return `${this.listId}-${index}`;
  }

  protected onInputKeydown(event: KeyboardEvent): void {
    const last = this.$showAllIndex();
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        this.$open.set(true);
        this.$activeIndex.update((i) => (i >= last ? 0 : i + 1));
        break;
      case 'ArrowUp':
        event.preventDefault();
        this.$activeIndex.update((i) => (i <= 0 ? last : i - 1));
        break;
      case 'Enter': {
        event.preventDefault();
        if (!isSearchable(this.$query())) {
          return;
        }
        const hit = this._$flat()[this.$activeIndex()];
        if (hit && this.$showPopover()) {
          this.open(hit);
        } else {
          this.showAll();
        }
        break;
      }
      case 'Escape':
        if (this.$open()) {
          event.preventDefault();
          this.$open.set(false);
        } else {
          this._input().nativeElement.blur();
        }
        break;
    }
  }

  protected open(hit: SearchHitModel): void {
    const link = hitLink(hit);
    this.reset();
    void this._router.navigate([link.route], { queryParams: link.queryParams });
  }

  protected showAll(): void {
    const q = normalizeQuery(this.$query());
    this.reset();
    void this._router.navigate(['/app/search'], { queryParams: { q } });
  }

  protected onDocumentKeydown(event: KeyboardEvent): void {
    if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === 'k') {
      event.preventDefault();
      const input = this._input().nativeElement;
      input.focus();
      input.select();
      this.$open.set(true);
    }
  }

  protected onDocumentPointerDown(event: PointerEvent): void {
    if (!this._host.nativeElement.contains(event.target as Node)) {
      this.$open.set(false);
    }
  }

  private reset(): void {
    this.$query.set('');
    this.$open.set(false);
    this._input().nativeElement.blur();
  }
}
