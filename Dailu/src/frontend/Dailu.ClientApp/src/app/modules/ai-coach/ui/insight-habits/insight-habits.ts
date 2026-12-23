import { ChangeDetectionStrategy, Component, computed, inject, input, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Store } from '@ngxs/store';
import { Button } from 'primeng/button';
import { Skeleton } from 'primeng/skeleton';
import { HabitStateSelectors } from '@habits/state/habit.selector';
import { InsightPeriod } from '@ai-coach/enums/insight-period.enum';
import { InsightHabitModel } from '@ai-coach/models/insight-habit.model';
import { InsightHabitsService } from '@ai-coach/services/insight-habits.service';

// Monday first; `day` as in `Date.getDay()`
const WEEK = [
  { day: 1, name: 'Monday' },
  { day: 2, name: 'Tuesday' },
  { day: 3, name: 'Wednesday' },
  { day: 4, name: 'Thursday' },
  { day: 5, name: 'Friday' },
  { day: 6, name: 'Saturday' },
  { day: 0, name: 'Sunday' },
];

/** Every habit's numbers behind one weekly insight. Loads them when it appears. */
@Component({
  selector: 'app-insight-habits',
  imports: [RouterLink, Button, Skeleton],
  providers: [InsightHabitsService],
  templateUrl: './insight-habits.html',
  styleUrl: './insight-habits.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InsightHabits implements OnInit {
  readonly period = input.required<InsightPeriod>();
  readonly periodStart = input.required<string>();

  private readonly _service = inject(InsightHabitsService);
  private readonly _$habits = inject(Store).selectSignal(HabitStateSelectors.getSlices.habits);

  protected readonly $state = this._service.$state;

  protected readonly $rows = computed(() => {
    const existing = new Set(this._$habits().map((h) => h.id));
    return this._service.$habits().map((habit) => ({
      id: habit.habitId,
      name: habit.name,
      canOpen: existing.has(habit.habitId), // it can be deleted by now
      result: resultLabel(habit),
      change: changeLabel(habit),
      days: WEEK.map(({ day, name }) => ({ name, isLogged: habit.loggedDays.includes(day) })),
      daysLabel: loggedLabel(habit),
    }));
  });

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this._service.load(this.period(), this.periodStart());
  }
}

function resultLabel({ planned, done }: InsightHabitModel): string {
  if (planned === 0) {
    return `${days(done)}, no weekly plan`;
  }
  return `${done} of ${days(planned)}`;
}

function changeLabel({ done, doneBefore }: InsightHabitModel): string {
  if (done === doneBefore) {
    return 'Same as the week before';
  }
  const direction = done > doneBefore ? 'more' : 'fewer';
  return `${Math.abs(done - doneBefore)} ${direction} than the week before`;
}

function loggedLabel({ loggedDays }: InsightHabitModel): string {
  const names = WEEK.filter(({ day }) => loggedDays.includes(day)).map(({ name }) => name);
  if (names.length === 0) {
    return 'Nothing logged';
  }
  return `Logged on ${names.join(', ')}`;
}

function days(count: number): string {
  return count === 1 ? '1 day' : `${count} days`;
}
