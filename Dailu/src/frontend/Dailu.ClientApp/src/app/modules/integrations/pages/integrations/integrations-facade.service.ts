import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ParamMap } from '@angular/router';
import { Store } from '@ngxs/store';
import { MessageService } from 'primeng/api';
import { catchError, finalize, forkJoin, map, of, Subscription, switchMap } from 'rxjs';
import { HabitEntryGetHabitEntries } from '@habit-entries/state/habit-entry.action';
import { HabitEntryStateSelectors } from '@habit-entries/state/habit-entry.selector';
import { HabitStateSelectors } from '@habits/state/habit.selector';
import { IntegrationApi } from '@integrations/api/integration.api';
import { IntegrationProviderType } from '@integrations/models/integration-summary.model';
import { IntegrationStateSelectors } from '@integrations/state/integration.selector';
import {
  IntegrationFetchSummaries,
  IntegrationGetGithubProfile,
  IntegrationGetGoogleHealthProfile,
  IntegrationGetSummaries,
  IntegrationRevoke,
} from '@integrations/state/integration.action';
import {
  integrationCards,
  integrationsSubtitle,
  PROVIDERS,
  removedAt,
  SyncLogRow,
  syncLogRows,
  SyncLogs,
} from '@integrations/lib/integration-cards';
import {
  OAuthConnectionError,
  OAuthPopupBlockedError,
  OAuthPopupService,
} from '@shared/lib/oauth-popup/oauth-popup.service';
import { ProblemDetailsModel } from '@shared/lib/api/models/problem-details.model';

/** Sync log entries fetched per provider. */
const LOG_SIZE = 20;

/** Query params and popup channel the backend's OAuth callback uses, per provider. */
const CALLBACK_KEYS: Record<IntegrationProviderType, string> = {
  github: 'github',
  strava: 'strava',
  'google-health': 'google_health',
};

/**
 * The backend's reason for a failed sync: a plain string for 400/404 (e.g. the cooldown),
 * ProblemDetails `detail` for a failed sync.
 */
function syncErrorMessage(err: unknown): string | null {
  if (!(err instanceof HttpErrorResponse)) {
    return null;
  }
  if (typeof err.error === 'string' && err.error) {
    return err.error;
  }
  const detail = (err.error as ProblemDetailsModel | null)?.detail;
  return detail ? detail : null;
}

/** Everything the Integrations page shows and does. Provided per page. */
@Injectable()
export class IntegrationsFacadeService {
  private readonly _store = inject(Store);
  private readonly _api = inject(IntegrationApi);
  private readonly _messageService = inject(MessageService);
  private readonly _oauthPopup = inject(OAuthPopupService);
  private readonly _destroyRef = inject(DestroyRef);

  private readonly _$summaries = this._store.selectSignal(IntegrationStateSelectors.getSlices.summaries);
  private readonly _$githubProfile = this._store.selectSignal(IntegrationStateSelectors.getSlices.githubProfile);
  private readonly _$googleProfile = this._store.selectSignal(IntegrationStateSelectors.getSlices.googleHealthProfile);
  private readonly _$habits = this._store.selectSignal(HabitStateSelectors.getSlices.habits);
  private readonly _$entries = this._store.selectSignal(HabitEntryStateSelectors.getSlices.habitEntries);

  public readonly $isLoading = computed(() => this._$summaries() === null);

  private readonly _$connecting = signal<IntegrationProviderType | null>(null);
  public readonly $connecting = this._$connecting.asReadonly();
  private readonly _$disconnecting = signal<IntegrationProviderType | null>(null);
  public readonly $disconnecting = this._$disconnecting.asReadonly();
  private readonly _$syncing = signal<IntegrationProviderType | null>(null);
  public readonly $syncing = this._$syncing.asReadonly();

  private readonly _$logs = signal<SyncLogs>({});

  public readonly $cards = computed(() =>
    integrationCards(
      this._$summaries() ?? [],
      this._$habits(),
      new Date(),
      {
        github: this._$githubProfile()?.login,
        googleHealth: this._$googleProfile()?.name ?? this._$googleProfile()?.email,
      },
      removedAt(this._$logs()),
    ),
  );
  public readonly $subtitle = computed(() => integrationsSubtitle(this.$cards()));

  private readonly _$isLoadingLogs = signal(false);
  public readonly $isLoadingLogs = this._$isLoadingLogs.asReadonly();
  private readonly _$logsFailed = signal(false);
  public readonly $logsFailed = this._$logsFailed.asReadonly();
  public readonly $logRows = computed(() => syncLogRows(this._$logs(), this._$entries(), new Date()));
  private readonly _$showEmptySyncs = signal(false);
  /** Off by default: workers sync every few minutes, so empty syncs would push the real ones out. */
  public readonly $showEmptySyncs = this._$showEmptySyncs.asReadonly();
  private _logsRequest: Subscription | null = null;

  /** Connected providers, as a stable key so the log only reloads when it changes; null until loaded. */
  private readonly _$connected = computed(
    () => this._$summaries()?.map((s) => s.type).sort().join(',') ?? null,
  );

  constructor() {
    effect(() => {
      const key = this._$connected();
      if (key === null) {
        return;
      }
      const connected = key.split(',').filter(Boolean) as IntegrationProviderType[];
      untracked(() => {
        // Profiles give the "Connected as …" names.
        if (connected.includes('github')) {
          this._store.dispatch(new IntegrationGetGithubProfile());
        }
        if (connected.includes('google-health')) {
          this._store.dispatch(new IntegrationGetGoogleHealthProfile());
        }
        this.loadLogs();
      });
    });
  }

  public init(): void {
    this._store.dispatch(new IntegrationGetSummaries());
  }

  /**
   * The OAuth callback opens this page in the popup (`/integrations/<provider>`);
   * there it only reports back to the opener and closes.
   */
  public handleCallback(provider: string | null, params: ParamMap): boolean {
    const type = PROVIDERS.find((p) => p.type === provider)?.type;
    if (!type) {
      return false;
    }
    const key = CALLBACK_KEYS[type];
    return this._oauthPopup.handleCallbackIfInPopup(params, `${key}_connected`, `${key}_error`, `${key}_oauth`);
  }

  public connect(type: IntegrationProviderType): void {
    if (this._$connecting()) {
      return;
    }
    const name = this._name(type);
    this._$connecting.set(type);
    this._api.getConnectUrl(type)
      .pipe(
        switchMap(({ authUrl }) => this._oauthPopup.open(authUrl, `${CALLBACK_KEYS[type]}_oauth`)),
        finalize(() => this._$connecting.set(null)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        next: () => {
          this._store.dispatch(new IntegrationFetchSummaries());
          this._messageService.add({ severity: 'success', summary: 'Connected', detail: `${name} is connected.`, life: 3000 });
        },
        error: (err: unknown) => {
          if (err instanceof OAuthPopupBlockedError) {
            this._messageService.add({
              severity: 'warn',
              summary: 'Popup blocked',
              detail: 'Please allow popups for this site and try again.',
              life: 5000,
            });
            return;
          }
          const detail =
            err instanceof OAuthConnectionError
              ? `Failed to connect ${name}. Please try again.`
              : `Failed to start the ${name} connection.`;
          this._messageService.add({ severity: 'error', summary: 'Error', detail, life: 4000 });
        },
      });
  }

  public disconnect(type: IntegrationProviderType): void {
    if (this._$disconnecting()) {
      return;
    }
    const name = this._name(type);
    this._$disconnecting.set(type);
    this._store
      .dispatch(new IntegrationRevoke(type))
      .pipe(
        finalize(() => this._$disconnecting.set(null)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        next: () =>
          this._messageService.add({ severity: 'success', summary: 'Disconnected', detail: `${name} is disconnected.`, life: 3000 }),
        error: () =>
          this._messageService.add({ severity: 'error', summary: 'Error', detail: `Failed to disconnect ${name}.`, life: 3000 }),
      });
  }

  public sync(type: IntegrationProviderType): void {
    if (this._$syncing()) {
      return;
    }
    const name = this._name(type);
    this._$syncing.set(type);
    this._api
      .sync(type)
      .pipe(
        finalize(() => {
          this._$syncing.set(null);
          // Both outcomes can add a sync log row and change the card's status.
          this._store.dispatch(new IntegrationFetchSummaries());
          this.loadLogs();
        }),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        next: ({ activitiesCount }) => {
          // The count is what the provider returned; habits match it later, and only if one uses the source.
          const found = `${activitiesCount} ${activitiesCount === 1 ? 'activity' : 'activities'} found`;
          const isUsed = this.$cards().find((c) => c.type === type)?.usedBy.length;
          this._messageService.add({
            severity: 'success',
            summary: 'Synced',
            detail: isUsed || activitiesCount === 0
              ? `${name} synced, ${found}.`
              : `${name} synced, ${found}. No habit uses ${name} yet, so nothing was logged.`,
            life: 4000,
          });
        },
        error: (err: unknown) =>
          this._messageService.add({
            severity: 'error',
            summary: 'Sync failed',
            detail: syncErrorMessage(err) ?? `Failed to sync ${name}. Please try again.`,
            life: 5000,
          }),
      });
  }

  public setShowEmptySyncs(show: boolean): void {
    this._$showEmptySyncs.set(show);
    this.loadLogs();
  }

  /** Entries are created shortly after a sync, so the loaded ones can miss the newest matches. */
  public refreshMatches(row: SyncLogRow): void {
    if (row.activities.some((a) => a.habits.length === 0)) {
      this._store.dispatch(new HabitEntryGetHabitEntries());
    }
  }

  /** Every provider, connected or not: the history stays after a disconnect. */
  public loadLogs(): void {
    this._logsRequest?.unsubscribe();
    this._$isLoadingLogs.set(true);
    // One failing provider shouldn't hide the others' logs.
    const requests = PROVIDERS.map(({ type }) =>
      this._api.getSyncLogs(type, LOG_SIZE, this._$showEmptySyncs()).pipe(
        map(({ logs }) => [type, logs] as const),
        catchError(() => of(null)),
      ),
    );
    this._logsRequest = forkJoin(requests)
      .pipe(
        finalize(() => this._$isLoadingLogs.set(false)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe((results) => {
        const loaded = results.filter((r) => r !== null);
        this._$logs.set(Object.fromEntries(loaded) as SyncLogs);
        this._$logsFailed.set(loaded.length < results.length);
      });
  }

  private _name(type: IntegrationProviderType): string {
    return PROVIDERS.find((p) => p.type === type)!.name;
  }
}
