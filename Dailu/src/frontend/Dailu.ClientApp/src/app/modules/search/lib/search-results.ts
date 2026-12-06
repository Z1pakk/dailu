import { Observable, of } from 'rxjs';
import { catchError, debounceTime, distinctUntilChanged, map, scan, startWith, switchMap } from 'rxjs/operators';
import { SearchHitModel } from '@search/models/search-hit.model';
import { isSearchable, normalizeQuery } from '@search/lib/search-hits';

export type SearchStatus = 'idle' | 'loading' | 'done' | 'error';

export interface SearchResults {
  status: SearchStatus;
  query: string;
  hits: SearchHitModel[];
}

export const IDLE_RESULTS: SearchResults = { status: 'idle', query: '', hits: [] };

/** One step of the pipeline; `keepHits` = show the previous hits while this request runs. */
interface SearchStep extends SearchResults {
  keepHits: boolean;
}

/**
 * Search-as-you-type: debounce, skip queries under MIN_QUERY_LENGTH, cancel stale
 * requests (switchMap) and keep the last hits while loading, so the list doesn't flicker.
 */
export function searchResults(
  query$: Observable<string>,
  fetch: (query: string) => Observable<SearchHitModel[]>,
  debounceMs = 250,
): Observable<SearchResults> {
  return query$.pipe(
    map(normalizeQuery),
    debounceTime(debounceMs),
    distinctUntilChanged(),
    switchMap((query): Observable<SearchStep> => {
      if (!isSearchable(query)) {
        return of({ ...IDLE_RESULTS, keepHits: false });
      }
      return fetch(query).pipe(
        map((hits): SearchStep => ({ status: 'done', query, hits, keepHits: false })),
        catchError(() => of<SearchStep>({ status: 'error', query, hits: [], keepHits: false })),
        startWith<SearchStep>({ status: 'loading', query, hits: [], keepHits: true }),
      );
    }),
    scan(
      (prev: SearchResults, step: SearchStep): SearchResults => ({
        status: step.status,
        query: step.query,
        hits: step.keepHits ? prev.hits : step.hits,
      }),
      IDLE_RESULTS,
    ),
    startWith(IDLE_RESULTS),
  );
}
