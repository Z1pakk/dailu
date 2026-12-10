import { HabitModel } from '@habits/models/habit.model';
import { frequencyTypes } from '@habits/enums/frequency-type.enum';
import { habitStatuses } from '@habits/enums/habit-status.enum';
import { habitTypes } from '@habits/enums/habit-type.enum';
import { automationSources } from '@habits/enums/automation-source.enum';
import { IntegrationSummary } from '@integrations/models/integration-summary.model';
import { IntegrationSyncActivity, IntegrationSyncLog } from '@integrations/models/integration-sync-log.model';
import { HabitEntryModel } from '@habit-entries/models/habit-entry.model';
import { integrationCards, integrationsSubtitle, removedAt, syncLogRows } from './integration-cards';

const NOW = new Date('2026-11-10T14:30:00');

const minutesAgo = (m: number) => new Date(NOW.getTime() - m * 60_000).toISOString();

const log = (overrides: Partial<IntegrationSyncLog> = {}): IntegrationSyncLog => ({
  startedAtUtc: minutesAgo(2),
  finishedAtUtc: minutesAgo(2),
  status: 'success',
  activitiesCount: 1,
  errorMessage: null,
  activities: [],
  ...overrides,
});

const activity = (overrides: Partial<IntegrationSyncActivity> = {}): IntegrationSyncActivity => ({
  externalId: 'a1',
  occurredAtUtc: '2026-11-10T09:00:00',
  type: 'Push',
  notes: '[Push] dailu: fix login',
  value: 1,
  ...overrides,
});

const entry = (externalId: string | null, habitName: string) => ({ externalId, habitName }) as HabitEntryModel;

const habit = (overrides: Partial<HabitModel> = {}): HabitModel => ({
  id: 'code',
  name: 'Write code',
  type: habitTypes.binary,
  frequency: { type: frequencyTypes.daily, weekDays: [], monthDays: [], timesPerPeriod: 1 },
  timing: { at: null, durationMinutes: null },
  target: { value: 1, unit: '' },
  status: habitStatuses.ongoing,
  isArchived: false,
  tags: [],
  automationSource: automationSources.github,
  createdAtUtc: new Date('2026-01-01T10:00:00'),
  lastCompletedAtUtc: new Date('2026-01-01T10:00:00'),
  ...overrides,
});

const github = (overrides: Partial<Extract<IntegrationSummary, { type: 'github' }>> = {}): IntegrationSummary => ({
  type: 'github',
  expiresAtUtc: null,
  lastSync: log(),
  ...overrides,
});

describe('integration-cards', () => {
  describe('integrationCards', () => {
    it('should list every provider, connected or not', () => {
      const cards = integrationCards([github()], [], NOW, {});
      expect(cards.map((c) => [c.type, c.isConnected])).toEqual([
        ['github', true],
        ['strava', false],
        ['google-health', false],
      ]);
    });

    it('should say when a disconnected provider was removed, until it is connected again', () => {
      const removed = removedAt({ github: [log({ status: 'removed', startedAtUtc: '2026-11-08T12:00:00' }), log()], strava: [log()] });
      expect(removed).toEqual({ github: '2026-11-08T12:00:00' });
      expect(integrationCards([], [], NOW, {}, removed).map((c) => c.account)).toEqual([
        'Removed 8 Nov',
        'Not connected',
        'Not connected',
      ]);
      expect(integrationCards([github()], [], NOW, {}, removed)[0]!.account).toBe('Connected');
    });

    it('should describe a recent sync as live', () => {
      const [card] = integrationCards([github()], [], NOW, {});
      expect(card!.state).toBe('live');
      expect(card!.status).toBe('Live · synced 2 min ago');
    });

    it('should describe old, failed and missing syncs', () => {
      const status = (lastSync: IntegrationSyncLog | null) => integrationCards([github({ lastSync })], [], NOW, {})[0]!.status;
      expect(status(log({ finishedAtUtc: minutesAgo(180) }))).toBe('Synced 3 h ago');
      expect(status(log({ status: 'failed' }))).toBe('Last sync failed');
      expect(status(null)).toBe('Waiting for the first sync');
    });

    it('should show who is connected, falling back to "Connected"', () => {
      const strava: IntegrationSummary = {
        type: 'strava',
        expiresAtUtc: minutesAgo(-600),
        lastSync: null,
        athlete: { id: 1, username: 'marta', firstName: 'Marta', lastName: 'Kowalska', profileUrl: '' },
      };
      const cards = integrationCards([github(), strava], [], NOW, { github: 'marta-k' });
      expect(cards[0]!.account).toBe('Connected as @marta-k');
      expect(cards[1]!.account).toBe('Connected as Marta K.');
      expect(integrationCards([github()], [], NOW, {})[0]!.account).toBe('Connected');
    });

    it('should list the active habits each source drives', () => {
      const habits = [
        habit(),
        habit({ id: 'run', name: 'Morning run', automationSource: automationSources.strava }),
        habit({ id: 'old', name: 'Old', isArchived: true }),
        habit({ id: 'pill', name: 'Take a pill', automationSource: automationSources.none }),
      ];
      const [gh, strava, google] = integrationCards([], habits, NOW, {});
      expect(gh!.usedBy).toEqual(['Write code']);
      expect(strava!.usedBy).toEqual(['Morning run']);
      expect(google!.usedBy).toEqual([]);
    });

    it('should warn when the GitHub token expires soon or has expired', () => {
      const expiry = (days: number) =>
        integrationCards([github({ expiresAtUtc: minutesAgo(-days * 24 * 60) })], [], NOW, {})[0]!.warning;
      expect(expiry(30)).toBeNull();
      expect(expiry(3)).toBe('Token expires in 3 days');
      expect(expiry(-2)).toBe('Token expired — reconnect');
    });
  });

  describe('syncLogRows', () => {
    it('should merge providers newest first and label the result', () => {
      const rows = syncLogRows(
        {
          github: [log({ startedAtUtc: minutesAgo(10), activitiesCount: 2 })],
          strava: [
            log({ startedAtUtc: minutesAgo(5), activitiesCount: 0 }),
            log({ startedAtUtc: minutesAgo(60), status: 'failed', errorMessage: 'token refresh failed' }),
          ],
        },
        [],
        NOW,
      );
      expect(rows.map((r) => [r.provider, r.badge, r.tone, r.detail])).toEqual([
        ['Strava', 'No new activity', 'muted', '–'],
        ['GitHub', '2 new activities', 'success', 'Details were not saved'],
        ['Strava', 'Failed', 'danger', 'token refresh failed'],
      ]);
    });

    it('should show the time today and the date before today', () => {
      const rows = syncLogRows(
        { github: [log({ startedAtUtc: '2026-11-10T09:05:00' }), log({ startedAtUtc: '2026-11-08T22:40:00' })] },
        [],
        NOW,
      );
      expect(rows.map((r) => r.time)).toEqual(['09:05', '8 Nov 22:40']);
    });

    it('should show what was synced and the habits that got an entry from it', () => {
      const steps = activity({ externalId: 'google-health-steps-u-2026-11-09', type: 'Steps', notes: null, value: 8240 });
      const [row] = syncLogRows(
        { 'google-health': [log({ activitiesCount: 3, activities: [activity(), steps, activity({ externalId: 'a3', notes: null, type: null })] })] },
        [entry('a1', 'Code'), entry('a1', 'Code'), entry('a1', 'Learn'), entry(steps.externalId, 'Walking'), entry(null, 'Manual')],
        NOW,
      );
      expect(row!.detail).toBe('Code, Learn, Walking');
      expect(row!.activities.map((a) => [a.time, a.label, a.text, a.habits])).toEqual([
        ['10 Nov 09:00', 'Push', 'dailu: fix login', ['Code', 'Learn']],
        ['9 Nov', 'Steps', '8,240', ['Walking']],
        ['10 Nov 09:00', 'Activity', '', []],
      ]);
    });

    it('should say when no habit matched and when a provider was removed', () => {
      const rows = syncLogRows(
        { strava: [log({ status: 'removed', activitiesCount: 0 }), log({ startedAtUtc: minutesAgo(9), activities: [activity()] })] },
        [],
        NOW,
      );
      expect(rows.map((r) => [r.badge, r.detail])).toEqual([
        ['Removed', 'You disconnected it'],
        ['1 new activity', 'No habit matched'],
      ]);
    });
  });

  it('should summarise what is connected', () => {
    const subtitle = (summaries: IntegrationSummary[]) => integrationsSubtitle(integrationCards(summaries, [], NOW, {}));
    expect(subtitle([])).toBe('Nothing connected yet');
    expect(subtitle([github()])).toBe('1 connected · syncing every 2 min');
    expect(
      subtitle([github(), { type: 'google-health', expiresAtUtc: minutesAgo(-60), lastSync: null }]),
    ).toBe('2 connected · syncing every 2–5 min');
  });
});
