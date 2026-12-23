import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Button } from 'primeng/button';
import { Skeleton } from 'primeng/skeleton';
import { PageHeader } from '@layout/page-header/page-header';
import { CoachButton } from '@shared/ui/coach-button/coach-button';
import { insightPeriods } from '@ai-coach/enums/insight-period.enum';
import { weekLabel, weekNumber } from '@ai-coach/lib/insight-week';
import { InsightModel } from '@ai-coach/models/insight.model';
import { InsightHistoryService } from '@ai-coach/services/insight-history.service';
import { LatestInsightService } from '@ai-coach/services/latest-insight.service';
import { CoachChatStore } from '@ai-coach/state/coach-chat.store';
import { CoachOverlayService } from '@ai-coach/state/coach-overlay.service';
import { InsightHabits } from '@ai-coach/ui/insight-habits/insight-habits';
import { PromptChips } from '@ai-coach/ui/prompt-chips/prompt-chips';

const PROMPTS = ['Which habit slips most?', 'How was last month?', 'When am I most consistent?'] as const;

/**
 * Insights (Figma `118:5446` desktop, `126:8490` mobile): last week's review with a tip for every
 * habit, then the earlier weeks. Habits are loaded by the layout.
 */
@Component({
  selector: 'app-insights-page',
  imports: [Button, Skeleton, PageHeader, CoachButton, InsightHabits, PromptChips],
  providers: [LatestInsightService, InsightHistoryService],
  templateUrl: './insights-page.html',
  styleUrl: './insights-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InsightsPage {
  private readonly _latest = inject(LatestInsightService);
  private readonly _history = inject(InsightHistoryService);
  private readonly _chat = inject(CoachChatStore);
  private readonly _overlay = inject(CoachOverlayService);

  protected readonly prompts = PROMPTS;
  protected readonly $isCoachBusy = this._chat.$busy;

  /** Last week's insight; opening this page also starts its writing. */
  protected readonly $latestState = this._latest.$state;
  protected readonly $isLoading = this._history.$isLoading;
  protected readonly $hasFailed = this._history.$hasFailed;
  protected readonly $hasMore = this._history.$hasMore;

  /** The earlier week whose habits are shown. */
  protected readonly $openWeek = signal<string | null>(null);

  protected readonly $review = computed(() => {
    const latest = this._latest.$insight();
    if (!latest || this.$latestState() !== 'ready') {
      return null;
    }
    return toCard(latest);
  });

  protected readonly $earlier = computed(() => {
    const latestWeek = this._latest.$insight()?.periodStart;
    return this._history
      .$insights()
      .filter((insight) => insight.periodStart !== latestWeek) // it's the review on top
      .map(toCard);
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

  protected ask(prompt: string): void {
    this._chat.askInNewChat(prompt);
    this._overlay.open();
  }
}

function toCard(insight: InsightModel) {
  return {
    ...insight,
    week: weekNumber(insight.periodStart),
    dates: weekLabel(insight.periodStart),
  };
}
