import { ChangeDetectionStrategy, Component, computed, input, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { InputNumber } from 'primeng/inputnumber';
import { Popover } from 'primeng/popover';
import { TodayHabit } from '@dashboard/lib/dashboard-day';
import { AnyTimeLane as AnyTimeLaneModel } from '@habits/lib/habit-today';
import { AnyTimeLane } from '@habits/ui/any-time-lane/any-time-lane';
import { DayClock } from '@shared/ui/day-clock/day-clock';
import { ClockHabit } from '@shared/ui/day-clock/day-clock.model';

/** A manual check-off: 1 for a binary habit, the amount typed for a measurable one. */
export interface TodayCheck {
  habitId: string;
  value: number;
}

/**
 * Today card (Figma `54:2391`): habits scheduled today. Timed habits are on the dial, untimed
 * ones in the any-time lane under it; the checklist lists both.
 * Every habit can be checked by hand, automated and already-done ones too. A measurable habit
 * asks for the amount first, in a popover by its box.
 */
@Component({
  selector: 'app-today-card',
  imports: [RouterLink, FormsModule, Button, InputNumber, Popover, DayClock, AnyTimeLane],
  templateUrl: './today-card.html',
  styleUrl: './today-card.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TodayCard {
  public readonly $habits = input.required<readonly TodayHabit[]>({ alias: 'habits' });
  /** Habits whose check-off request is in flight. */
  public readonly $pendingIds = input<ReadonlySet<string>>(new Set(), { alias: 'pendingIds' });
  public readonly $lane = input.required<AnyTimeLaneModel>({ alias: 'lane' });
  public readonly $clock = input.required<readonly ClockHabit[]>({ alias: 'clock' });

  public readonly check = output<TodayCheck>();

  protected readonly $done = computed(() => this.$habits().filter((h) => h.isDone).length);
  protected readonly $left = computed(() => this.$habits().length - this.$done());

  private readonly _amountPopover = viewChild.required<Popover>('amountPopover');
  /** The measurable habit the amount popover is open for. */
  protected readonly $editing = signal<TodayHabit | null>(null);
  protected readonly $amount = signal<number | null>(null);
  protected readonly $canSubmit = computed(() => {
    const amount = this.$amount();
    return this.$editing() !== null && amount !== null && amount > 0;
  });

  protected canCheck(habit: TodayHabit): boolean {
    return !this.$pendingIds().has(habit.id);
  }

  protected onCheck(habit: TodayHabit, event: MouseEvent): void {
    if (!this.canCheck(habit)) {
      return;
    }
    if (!habit.measure) {
      this.check.emit({ habitId: habit.id, value: 1 });
      return;
    }
    this.$editing.set(habit);
    this.$amount.set(this._defaultAmount(habit));
    this._amountPopover().show(event, event.currentTarget);
  }

  protected submitAmount(): void {
    const habit = this.$editing();
    const amount = this.$amount();
    if (!habit || amount === null || amount <= 0) {
      return;
    }
    this.check.emit({ habitId: habit.id, value: Math.round(amount) });
    this._amountPopover().hide();
  }

  protected cancelAmount(): void {
    this._amountPopover().hide();
  }

  /** What's left to the target; nothing once it's reached, so an extra amount is typed on purpose. */
  private _defaultAmount(habit: TodayHabit): number | null {
    if (!habit.measure || habit.measure.remaining <= 0) {
      return null;
    }
    return habit.measure.remaining;
  }
}
