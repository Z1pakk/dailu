import { searchEntityTypes } from '@search/enums/search-entity-type.enum';
import { SearchHitModel } from '@search/models/search-hit.model';
import {
  countByType,
  flattenGroups,
  groupHits,
  highlight,
  hitMeta,
  hitShortMeta,
  hitTitleSegments,
  isSearchable,
} from './search-hits';

const hit = (overrides: Partial<SearchHitModel> = {}): SearchHitModel => ({
  entityType: searchEntityTypes.habit,
  entityId: 'e1',
  habitId: null,
  habitName: null,
  displayText: 'Morning run',
  occurredAtUtc: null,
  match: ['text'],
  score: 0.03,
  ...overrides,
});

/** Local-time ISO string, so tests pass in any timezone. */
const at = (day: string) => new Date(`${day}T10:00:00`).toISOString();

describe('search-hits', () => {
  describe('isSearchable', () => {
    it('needs at least 2 non-blank characters', () => {
      expect(isSearchable('r')).toBeFalse();
      expect(isSearchable('  r  ')).toBeFalse();
      expect(isSearchable('ru')).toBeTrue();
    });
  });

  describe('highlight', () => {
    it('marks every case-insensitive occurrence', () => {
      expect(highlight('Run, run', 'run')).toEqual([
        { text: 'Run', isMatch: true },
        { text: ', ', isMatch: false },
        { text: 'run', isMatch: true },
      ]);
    });

    it('keeps the original casing of the text', () => {
      expect(highlight('Morning run', 'RUN')).toEqual([
        { text: 'Morning ', isMatch: false },
        { text: 'run', isMatch: true },
      ]);
    });

    it('returns the whole text unmarked when nothing matches or the query is blank', () => {
      expect(highlight('Evening walk', 'run')).toEqual([{ text: 'Evening walk', isMatch: false }]);
      expect(highlight('Evening walk', '  ')).toEqual([{ text: 'Evening walk', isMatch: false }]);
    });
  });

  describe('hitTitleSegments', () => {
    it('does not mark semantic-only hits', () => {
      const segments = hitTitleSegments(hit({ match: ['semantic'] }), 'run');
      expect(segments).toEqual([{ text: 'Morning run', isMatch: false }]);
    });

    it('prefixes tags with # and still finds the match', () => {
      const segments = hitTitleSegments(hit({ entityType: searchEntityTypes.tag, displayText: 'Running club' }), 'run');
      expect(segments).toEqual([
        { text: '#', isMatch: false },
        { text: 'Run', isMatch: true },
        { text: 'ning club', isMatch: false },
      ]);
    });
  });

  describe('groupHits', () => {
    it('orders groups habits → tags → notes, keeps API order inside, drops empty groups', () => {
      const note = hit({ entityId: 'n1', entityType: searchEntityTypes.habitEntry });
      const habitA = hit({ entityId: 'h1' });
      const habitB = hit({ entityId: 'h2' });

      const groups = groupHits([note, habitA, habitB]);

      expect(groups.map((g) => g.label)).toEqual(['Habits', 'Notes']);
      expect(groups[0]?.hits.map((h) => h.entityId)).toEqual(['h1', 'h2']);
      expect(flattenGroups(groups).map((h) => h.entityId)).toEqual(['h1', 'h2', 'n1']);
    });
  });

  describe('countByType', () => {
    it('counts every type, zero included', () => {
      const counts = countByType([hit(), hit({ entityType: searchEntityTypes.tag })]);
      expect(counts[searchEntityTypes.habit]).toBe(1);
      expect(counts[searchEntityTypes.tag]).toBe(1);
      expect(counts[searchEntityTypes.habitEntry]).toBe(0);
    });
  });

  describe('meta', () => {
    const note = hit({
      entityType: searchEntityTypes.habitEntry,
      habitName: 'Morning run',
      occurredAtUtc: at('2026-09-20'),
    });

    it('shows type for habits and tags', () => {
      expect(hitMeta(hit())).toBe('Habit');
      expect(hitShortMeta(hit({ entityType: searchEntityTypes.tag }))).toBe('Tag');
    });

    it('shows habit name and date for notes', () => {
      expect(hitMeta(note)).toBe('Note · Morning run · Sep 20');
      expect(hitShortMeta(note)).toBe('Sep 20');
    });

    it('skips missing parts of a note', () => {
      expect(hitMeta(hit({ entityType: searchEntityTypes.habitEntry }))).toBe('Note');
    });
  });
});
