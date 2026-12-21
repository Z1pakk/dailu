import { HabitModel } from '@habits/models/habit.model';
import { HabitEntryModel } from '@habit-entries/models/habit-entry.model';
import { habitTypes } from '@habits/enums/habit-type.enum';
import { localDay } from '@shared/lib/date/local-day';

/*
 * When a habit counts as done on a day. Binary habits: any entry. Measurable habits (10,000
 * steps, 3 km): the day's entry values must add up to the target; below it the day is only in
 * progress. Days are local calendar days ('yyyy-MM-dd'); archived entries never count.
 */

export type DayStatus = 'done' | 'progress' | 'none';

export function hasTarget(habit: HabitModel): boolean {
  return habit.type === habitTypes.measurable && (habit.target?.value ?? 0) > 0;
}

/** Sum of the habit's entry values on `day`. */
export function dayTotal(habit: HabitModel, entries: readonly HabitEntryModel[], day: string): number {
  let total = 0;
  for (const entry of entries) {
    if (!entry.isArchived && entry.habitId === habit.id && localDay(entry.completedAtUtc) === day) {
      total += entry.value;
    }
  }
  return total;
}

export function dayStatus(habit: HabitModel, entries: readonly HabitEntryModel[], day: string): DayStatus {
  const hasEntry = entries.some(
    (e) => !e.isArchived && e.habitId === habit.id && localDay(e.completedAtUtc) === day,
  );
  if (!hasEntry) {
    return 'none';
  }
  if (!hasTarget(habit) || dayTotal(habit, entries, day) >= habit.target.value) {
    return 'done';
  }
  return 'progress';
}

/** "6,200 / 10,000 steps" for a measurable habit's day. */
export function dayProgressLabel(habit: HabitModel, entries: readonly HabitEntryModel[], day: string): string {
  const total = dayTotal(habit, entries, day).toLocaleString();
  const target = habit.target.value.toLocaleString();
  const unit = habit.target.unit.trim();
  if (unit) {
    return `${total} / ${target} ${unit}`;
  }
  return `${total} / ${target}`;
}

/**
 * The non-archived entries that complete their habit's day: every entry of a binary habit, and
 * the entries of a measurable habit only on days that reached the target. Everything that asks
 * "was it done that day?" by looking for an entry should look in these.
 * Entries of habits not in `habits` are kept as they are.
 */
export function completedEntries(
  habits: readonly HabitModel[],
  entries: readonly HabitEntryModel[],
): HabitEntryModel[] {
  const measurable = new Map(habits.filter(hasTarget).map((h) => [h.id, h]));
  const totals = new Map<string, number>(); // `${habitId}|${day}` -> sum
  for (const entry of entries) {
    if (entry.isArchived || !measurable.has(entry.habitId)) {
      continue;
    }
    const key = `${entry.habitId}|${localDay(entry.completedAtUtc)}`;
    totals.set(key, (totals.get(key) ?? 0) + entry.value);
  }

  return entries.filter((entry) => {
    if (entry.isArchived) {
      return false;
    }
    const habit = measurable.get(entry.habitId);
    if (!habit) {
      return true;
    }
    return (totals.get(`${entry.habitId}|${localDay(entry.completedAtUtc)}`) ?? 0) >= habit.target.value;
  });
}
