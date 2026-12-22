import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { AiCoachApi } from '@ai-coach/api/ai-coach.api';
import { InsightPeriod } from '@ai-coach/enums/insight-period.enum';
import { InsightModel } from '@ai-coach/models/insight.model';

/** The finished insights, loaded page by page. Provided by the page that lists them. */
@Injectable()
export class InsightHistoryService {
  private readonly _api = inject(AiCoachApi);
  private readonly _destroyRef = inject(DestroyRef);

  private readonly _$insights = signal<InsightModel[]>([]);
  private readonly _$hasMore = signal(false);
  private readonly _$isLoading = signal(false);
  private readonly _$hasFailed = signal(false);

  /** Newest first. */
  public readonly $insights = this._$insights.asReadonly();
  public readonly $hasMore = this._$hasMore.asReadonly();
  public readonly $isLoading = this._$isLoading.asReadonly();
  /** The last request broke; `loadMore()` tries the same page again. */
  public readonly $hasFailed = this._$hasFailed.asReadonly();

  private _period: InsightPeriod | null = null;

  /** Loads the newest page. Call it once, before `loadMore()`. */
  public load(period: InsightPeriod): void {
    this._period = period;
    this.loadMore();
  }

  /** Loads the next earlier page. */
  public loadMore(): void {
    if (!this._period || this._$isLoading()) {
      return;
    }
    this._$isLoading.set(true);
    this._$hasFailed.set(false);

    this._api
      .getInsights(this._period, this._$insights().at(-1)?.periodStart ?? null)
      .pipe(
        finalize(() => this._$isLoading.set(false)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        next: (page) => {
          this._$insights.update((loaded) => [...loaded, ...page.insights]);
          this._$hasMore.set(page.hasMore);
        },
        error: () => this._$hasFailed.set(true),
      });
  }
}
