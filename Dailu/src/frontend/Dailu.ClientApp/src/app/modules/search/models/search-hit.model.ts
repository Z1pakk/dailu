import { SearchEntityType } from '@search/enums/search-entity-type.enum';

/** Which search leg found the hit: substring/typo match, meaning (embedding), or both. */
export type SearchMatch = 'text' | 'semantic';

/** One item of `GET /search` (`SearchResponseItem` in Search.Api). */
export interface SearchHitModel {
  entityType: SearchEntityType;
  entityId: string;
  habitId: string | null;
  /** Only set for entry notes. */
  habitName: string | null;
  /** Habit name, tag name, or the note text. */
  displayText: string;
  /** Only set for entry notes. */
  occurredAtUtc: string | null;
  match: SearchMatch[];
  /** Fused RRF score — only meaningful for ordering. */
  score: number;
}
