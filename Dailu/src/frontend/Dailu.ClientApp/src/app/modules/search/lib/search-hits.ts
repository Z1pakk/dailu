import { format } from 'date-fns/format';
import { parseISO } from 'date-fns/parseISO';
import { SearchEntityType, searchEntityTypes } from '@search/enums/search-entity-type.enum';
import { SearchHitModel } from '@search/models/search-hit.model';

/*
 * Pure helpers shared by the top-bar popover and the /app/search page
 * (Figma "App · Search"): grouping, labels, links and match highlighting.
 */

/** Below this the box doesn't search. Two letters are cheap: the API skips the embedding call under 3. */
export const MIN_QUERY_LENGTH = 2;

export interface SearchGroup {
  type: SearchEntityType;
  label: string;
  hits: SearchHitModel[];
}

export interface HighlightSegment {
  text: string;
  isMatch: boolean;
}

export interface SearchLink {
  route: string;
  queryParams?: Record<string, string>;
}

/** Group order: habits and tags first — short queries usually target them. */
const GROUPS: readonly { type: SearchEntityType; label: string }[] = [
  { type: searchEntityTypes.habit, label: 'Habits' },
  { type: searchEntityTypes.tag, label: 'Tags' },
  { type: searchEntityTypes.habitEntry, label: 'Notes' },
];

export function normalizeQuery(query: string): string {
  return query.trim();
}

export function isSearchable(query: string): boolean {
  return normalizeQuery(query).length >= MIN_QUERY_LENGTH;
}

/** Hits split by type, in display order. Order inside a group is the API's (best first). Empty groups are dropped. */
export function groupHits(hits: readonly SearchHitModel[]): SearchGroup[] {
  return GROUPS.map((g) => ({ ...g, hits: hits.filter((h) => h.entityType === g.type) })).filter(
    (g) => g.hits.length > 0,
  );
}

export function countByType(hits: readonly SearchHitModel[]): Record<SearchEntityType, number> {
  const counts = {
    [searchEntityTypes.habit]: 0,
    [searchEntityTypes.tag]: 0,
    [searchEntityTypes.habitEntry]: 0,
  } as Record<SearchEntityType, number>;
  for (const hit of hits) {
    counts[hit.entityType] = (counts[hit.entityType] ?? 0) + 1;
  }
  return counts;
}

/** Hits in the same order the grouped list shows them — keyboard navigation walks this. */
export function flattenGroups(groups: readonly SearchGroup[]): SearchHitModel[] {
  return groups.flatMap((g) => g.hits);
}

export function typeLabel(type: SearchEntityType): string {
  switch (type) {
    case searchEntityTypes.habit:
      return 'Habit';
    case searchEntityTypes.tag:
      return 'Tag';
    case searchEntityTypes.habitEntry:
      return 'Note';
  }
}

export function typeIcon(type: SearchEntityType): string {
  switch (type) {
    case searchEntityTypes.habit:
      return 'pi pi-check-circle';
    case searchEntityTypes.tag:
      return 'pi pi-tag';
    case searchEntityTypes.habitEntry:
      return 'pi pi-list';
  }
}

/** Tags are stored without the '#'; the app always shows them with it. */
export function hitTitle(hit: SearchHitModel): string {
  return hit.entityType === searchEntityTypes.tag ? `#${hit.displayText}` : hit.displayText;
}

function noteDate(hit: SearchHitModel): string | null {
  return hit.occurredAtUtc ? format(parseISO(hit.occurredAtUtc), 'MMM d') : null;
}

/** Popover: one short word on the right — the type, or the date for notes. */
export function hitShortMeta(hit: SearchHitModel): string {
  return hit.entityType === searchEntityTypes.habitEntry ? (noteDate(hit) ?? 'Note') : typeLabel(hit.entityType);
}

/** Search page: "Note · Morning run · Sep 20", "Habit", "Tag". */
export function hitMeta(hit: SearchHitModel): string {
  if (hit.entityType !== searchEntityTypes.habitEntry) {
    return typeLabel(hit.entityType);
  }
  return ['Note', hit.habitName, noteDate(hit)].filter((part): part is string => !!part).join(' · ');
}

/** Where a hit leads. There are no detail pages yet, so each type opens its list. */
export function hitLink(hit: SearchHitModel): SearchLink {
  switch (hit.entityType) {
    case searchEntityTypes.habit:
      return { route: '/app/habits' };
    case searchEntityTypes.tag:
      return { route: '/app/tags' };
    case searchEntityTypes.habitEntry:
      return { route: '/app/entries' };
  }
}

/**
 * Splits `text` into plain and matched parts, case-insensitive, every occurrence.
 * Only call it for hits whose `match` includes 'text' — semantic-only hits have nothing to mark.
 */
export function highlight(text: string, query: string): HighlightSegment[] {
  const needle = normalizeQuery(query).toLowerCase();
  if (!needle) {
    return [{ text, isMatch: false }];
  }

  const haystack = text.toLowerCase();
  const segments: HighlightSegment[] = [];
  let from = 0;
  let at = haystack.indexOf(needle, from);
  while (at !== -1) {
    if (at > from) {
      segments.push({ text: text.slice(from, at), isMatch: false });
    }
    segments.push({ text: text.slice(at, at + needle.length), isMatch: true });
    from = at + needle.length;
    at = haystack.indexOf(needle, from);
  }
  if (from < text.length) {
    segments.push({ text: text.slice(from), isMatch: false });
  }
  return segments;
}

/** Highlighted title for a hit: marks the query only when the text leg found it. */
export function hitTitleSegments(hit: SearchHitModel, query: string): HighlightSegment[] {
  const title = hitTitle(hit);
  return hit.match.includes('text') ? highlight(title, query) : [{ text: title, isMatch: false }];
}
