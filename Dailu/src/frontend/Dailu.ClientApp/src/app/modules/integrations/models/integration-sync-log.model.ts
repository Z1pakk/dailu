export type IntegrationSyncStatus = 'success' | 'failed' | 'removed';

/** What one synced activity was. Habit entries created from it have the same `externalId`. */
export interface IntegrationSyncActivity {
  externalId: string;
  occurredAtUtc: string;
  type: string | null;
  notes: string | null;
  value: number;
}

export interface IntegrationSyncLog {
  startedAtUtc: string;
  finishedAtUtc: string;
  status: IntegrationSyncStatus;
  activitiesCount: number;
  errorMessage: string | null;
  /** Empty in `lastSync` and in logs written before activities were stored. */
  activities: IntegrationSyncActivity[];
}
