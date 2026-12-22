import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, expand, switchMap, take, timer } from 'rxjs';
import { AiCoachApi } from '@ai-coach/api/ai-coach.api';
import { InsightPeriod } from '@ai-coach/enums/insight-period.enum';
import { insightStatuses } from '@ai-coach/enums/insight-status.enum';
import { InsightModel } from '@ai-coach/models/insight.model';

export type LatestInsightState = 'loading' | 'pending' | 'ready' | 'empty' | 'failed';

export const POLL_INTERVAL_MS = 3000;
export const MAX_POLLS = 20; // about a minute

/**
 * Loads the insight about the last finished period and asks again while the server is still writing it.
 * Provided by the component that shows it, so leaving the page stops the polling.
 */
@Injectable()
export class LatestInsightService {
  private readonly _api = inject(AiCoachApi);
  private readonly _destroyRef = inject(DestroyRef);

  private readonly _$insight = signal<InsightModel | null>(null);
  /** The request broke, or the server took too long. */
  private readonly _$gaveUp = signal(false);

  public readonly $insight = this._$insight.asReadonly();

  public readonly $state = computed<LatestInsightState>(() => {
    if (this._$gaveUp()) {
      return 'failed';
    }
    switch (this._$insight()?.status) {
      case undefined:
        return 'loading';
      case insightStatuses.pending:
        return 'pending';
      case insightStatuses.ready:
        return 'ready';
      case insightStatuses.noData:
        return 'empty';
      default:
        return 'failed';
    }
  });

  public load(period: InsightPeriod): void {
    this._api
      .getLatestInsight(period)
      .pipe(
        // the next call starts 3 s after the last answer, so slow answers never pile up
        expand((insight) => {
          if (insight.status !== insightStatuses.pending) {
            return EMPTY;
          }
          return timer(POLL_INTERVAL_MS).pipe(switchMap(() => this._api.getLatestInsight(period)));
        }),
        take(MAX_POLLS),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        next: (insight) => this._$insight.set(insight),
        error: () => this._$gaveUp.set(true),
        complete: () => this._$gaveUp.set(this.$state() === 'pending'),
      });
  }
}
