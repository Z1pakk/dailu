import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Store } from '@ngxs/store';
import { Button } from 'primeng/button';
import { Skeleton } from 'primeng/skeleton';
import { HabitStateSelectors } from '@habits/state/habit.selector';
import { PageHeader } from '@layout/page-header/page-header';
import { CoachButton } from '@shared/ui/coach-button/coach-button';
import { insightPeriods } from '@ai-coach/enums/insight-period.enum';
import { weekLabel } from '@ai-coach/lib/insight-week';
import { InsightHistoryService } from '@ai-coach/services/insight-history.service';
import { LatestInsightService } from '@ai-coach/services/latest-insight.service';
import { InsightHabits } from '@ai-coach/ui/insight-habits/insight-habits';

/** Every finished weekly insight, newest first. Habits are loaded by the layout. */
@Component({
  selector: 'app-insights-page',
  imports: [RouterLink, Button, Skeleton, PageHeader, CoachButton, InsightHabits],
  providers: [LatestInsightService, InsightHistoryService],
  templateUrl: './insights-page.html',
  styleUrl: './insights-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InsightsPage {
  private readonly _latest = inject(LatestInsightService);
  private readonly _history = inject(InsightHistoryService);

  private readonly _$habits = inject(Store).selectSignal(HabitStateSelectors.getSlices.habits);

  /** The week whose habits are shown. `?week=` (dashboard card) opens one from the start. */
  protected readonly $openWeek = signal(inject(ActivatedRoute).snapshot.queryParamMap.get('week'));

  /** Last week's insight; opening this page also starts its writing. */
  protected readonly $latestState = this._latest.$state;
  protected readonly $isLoading = this._history.$isLoading;
  protected readonly $hasFailed = this._history.$hasFailed;
  protected readonly $hasMore = this._history.$hasMore;

  protected readonly $cards = computed(() => {
    const insights = [...this._history.$insights()];

    // finished after the list was loaded: put it on top
    const latest = this._latest.$insight();
    if (latest && this.$latestState() === 'ready' && insights[0]?.periodStart !== latest.periodStart) {
      insights.unshift(latest);
    }

    const habitNames = new Map(this._$habits().map((h) => [h.id, h.name]));
    return insights.map((insight) => ({
      ...insight,
      week: weekLabel(insight.periodStart),
      // undefined when the tip is general or the habit is gone: no link then
      habitName: insight.habitId ? habitNames.get(insight.habitId) : undefined,
    }));
  });

  constructor() {
    this._latest.load(insightPeriods.weekly);
    this._history.load(insightPeriods.weekly);
  }

  protected toggle(periodStart: string): void {
    this.$openWeek.update((open) => (open === periodStart ? null : periodStart));
  }

  protected loadMore(): void {
    this._history.loadMore();
  }
}
