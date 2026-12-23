import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AiCoachApi } from '@ai-coach/api/ai-coach.api';
import { InsightPeriod } from '@ai-coach/enums/insight-period.enum';
import { InsightHabitModel } from '@ai-coach/models/insight-habit.model';

export type InsightHabitsState = 'loading' | 'ready' | 'failed';

/** What one insight says about each habit. Provided by the component that shows them. */
@Injectable()
export class InsightHabitsService {
  private readonly _api = inject(AiCoachApi);
  private readonly _destroyRef = inject(DestroyRef);

  private readonly _$habits = signal<InsightHabitModel[]>([]);
  private readonly _$state = signal<InsightHabitsState>('loading');

  /** Most missed first. */
  public readonly $habits = this._$habits.asReadonly();
  public readonly $state = this._$state.asReadonly();

  /** Call it again to retry after a failure. */
  public load(period: InsightPeriod, periodStart: string): void {
    this._$state.set('loading');

    this._api
      .getInsightHabits(period, periodStart)
      .pipe(takeUntilDestroyed(this._destroyRef))
      .subscribe({
        next: (habits) => {
          this._$habits.set(habits);
          this._$state.set('ready');
        },
        error: () => this._$state.set('failed'),
      });
  }
}
