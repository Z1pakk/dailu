import { AfterViewInit, ChangeDetectionStrategy, Component, computed, ElementRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { map } from 'rxjs/operators';
import { Button } from 'primeng/button';
import { IconField } from 'primeng/iconfield';
import { InputIcon } from 'primeng/inputicon';
import { InputText } from 'primeng/inputtext';
import { Tag } from 'primeng/tag';
import { Tooltip } from 'primeng/tooltip';
import { StreakChip } from '@habits/ui/streak-chip/streak-chip';
import { CoachButton } from '@shared/ui/coach-button/coach-button';
import { SearchApi } from '@search/api/search.api';
import { SearchEntityType, searchEntityTypes } from '@search/enums/search-entity-type.enum';
import { SearchHitModel } from '@search/models/search-hit.model';
import {
  countByType,
  groupHits,
  hitLink,
  hitMeta,
  hitTitleSegments,
  isSearchable,
  normalizeQuery,
  typeIcon,
} from '@search/lib/search-hits';
import { IDLE_RESULTS, searchResults } from '@search/lib/search-results';
import { SearchHighlight } from '@search/ui/search-highlight/search-highlight';

/** The API's max; filters are applied client-side so their counts come from one request. */
const PAGE_TAKE = 25;

type TypeFilter = 'all' | SearchEntityType;

interface FilterOption {
  value: TypeFilter;
  label: string;
  count: number;
}

/** Full results, opened by "Show all" in the top-bar popover (Figma "App · Search · Results"). */
@Component({
  selector: 'app-search-page',
  imports: [FormsModule, RouterLink, Button, IconField, InputIcon, InputText, Tag, Tooltip, StreakChip, CoachButton, SearchHighlight],
  templateUrl: './search-page.html',
  styleUrl: './search-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchPage implements AfterViewInit {
  private readonly _api = inject(SearchApi);
  private readonly _router = inject(Router);
  private readonly _route = inject(ActivatedRoute);
  private readonly _input = viewChild.required<ElementRef<HTMLInputElement>>('input');

  protected readonly typeIcon = typeIcon;
  protected readonly hitMeta = hitMeta;
  protected readonly hitLink = hitLink;
  protected readonly isSearchable = isSearchable;

  protected readonly $query = signal(this._route.snapshot.queryParamMap.get('q') ?? '');
  protected readonly $type = signal<TypeFilter>('all');

  protected readonly $results = toSignal(
    searchResults(toObservable(this.$query), (q) => this._api.search(q, PAGE_TAKE).pipe(map((r) => r.items))),
    { initialValue: IDLE_RESULTS },
  );

  protected readonly $filters = computed((): FilterOption[] => {
    const hits = this.$results().hits;
    const counts = countByType(hits);
    return [
      { value: 'all', label: 'All', count: hits.length },
      { value: searchEntityTypes.habit, label: 'Habits', count: counts[searchEntityTypes.habit] },
      { value: searchEntityTypes.tag, label: 'Tags', count: counts[searchEntityTypes.tag] },
      { value: searchEntityTypes.habitEntry, label: 'Notes', count: counts[searchEntityTypes.habitEntry] },
    ];
  });

  protected readonly $groups = computed(() => {
    const type = this.$type();
    const hits = this.$results().hits;
    return groupHits(type === 'all' ? hits : hits.filter((h) => h.entityType === type));
  });

  constructor() {
    // "Show all" from the popover while already on this page reuses the component: follow the URL.
    this._route.queryParamMap.pipe(takeUntilDestroyed()).subscribe((params) => {
      const q = params.get('q') ?? '';
      if (normalizeQuery(q) !== normalizeQuery(this.$query())) {
        this.$query.set(q);
        this.$type.set('all');
      }
    });
  }

  ngAfterViewInit(): void {
    this._input().nativeElement.focus();
  }

  protected onQueryChange(value: string): void {
    this.$query.set(value);
    // Keep the URL shareable and the back button sane: replace, don't push.
    void this._router.navigate([], {
      relativeTo: this._route,
      queryParams: { q: normalizeQuery(value) || null },
      replaceUrl: true,
    });
  }

  protected clear(): void {
    this.onQueryChange('');
    this._input().nativeElement.focus();
  }

  protected titleSegments(hit: SearchHitModel) {
    return hitTitleSegments(hit, this.$results().query);
  }
}
