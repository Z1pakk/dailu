import { ChangeDetectionStrategy, Component, computed, inject, input, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { Store } from '@ngxs/store';
import { Button } from 'primeng/button';
import { Skeleton } from 'primeng/skeleton';
import { HabitStateSelectors } from '@habits/state/habit.selector';
import { InsightPeriod } from '@ai-coach/enums/insight-period.enum';
import { weekLabel } from '@ai-coach/lib/insight-week';
import { openHabitButtonTokens } from '@ai-coach/lib/open-habit-button';
import { InsightHabitModel } from '@ai-coach/models/insight-habit.model';
import { InsightHabitsService } from '@ai-coach/services/insight-habits.service';
import { CoachChatStore } from '@ai-coach/state/coach-chat.store';
import { CoachOverlayService } from '@ai-coach/state/coach-overlay.service';

/** What one weekly insight says about every habit (Figma "Insight item" `117:5839`). Loads it when it appears. */
@Component({
  selector: 'app-insight-habits',
  imports: [Button, Skeleton],
  providers: [InsightHabitsService],
  templateUrl: './insight-habits.html',
  styleUrl: './insight-habits.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InsightHabits implements OnInit {
  readonly period = input.required<InsightPeriod>();
  readonly periodStart = input.required<string>();

  private readonly _service = inject(InsightHabitsService);
  private readonly _router = inject(Router);
  private readonly _chat = inject(CoachChatStore);
  private readonly _overlay = inject(CoachOverlayService);
  private readonly _$habits = inject(Store).selectSignal(HabitStateSelectors.getSlices.habits);

  protected readonly openHabitTokens = openHabitButtonTokens;
  protected readonly $isCoachBusy = this._chat.$busy;
  protected readonly $state = this._service.$state;

  protected readonly $rows = computed(() => {
    const existing = new Set(this._$habits().map((h) => h.id));
    return this._service.$habits().map((habit) => ({
      ...habit,
      canOpen: existing.has(habit.habitId), // it can be deleted by now
    }));
  });

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this._service.load(this.period(), this.periodStart());
  }

  protected openHabit(habitId: string): void {
    void this._router.navigate(['/app/habits'], { queryParams: { habit: habitId } });
  }

  /** The coach gets the tip as context: it doesn't know what this page shows. */
  protected askCoach({ name, text }: InsightHabitModel): void {
    const week = weekLabel(this.periodStart());
    this._chat.askInNewChat(`About my habit “${name}”, your insight for ${week} says: “${text}” What should I do next?`);
    this._overlay.open();
  }
}
