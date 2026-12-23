import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { Skeleton } from 'primeng/skeleton';
import { insightPeriods } from '@ai-coach/enums/insight-period.enum';
import { openHabitButtonTokens } from '@ai-coach/lib/open-habit-button';
import { LatestInsightService } from '@ai-coach/services/latest-insight.service';

/**
 * AI insights card (Figma `162:12142`): one AI-written insight about the last finished week.
 */
@Component({
  selector: 'app-ai-insights-card',
  imports: [RouterLink, Button, Skeleton],
  providers: [LatestInsightService],
  templateUrl: './ai-insights-card.html',
  styleUrl: './ai-insights-card.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AiInsightsCard {
  private readonly _service = inject(LatestInsightService);
  private readonly _router = inject(Router);

  protected readonly openHabitTokens = openHabitButtonTokens;
  protected readonly $insight = this._service.$insight;
  protected readonly $state = this._service.$state;

  constructor() {
    this._service.load(insightPeriods.weekly);
  }

  protected openAll(): void {
    void this._router.navigate(['/app/insights']);
  }

  protected openHabit(): void {
    const habit = this.$insight()?.habitId;
    if (habit) {
      void this._router.navigate(['/app/habits'], { queryParams: { habit } });
    }
  }
}
