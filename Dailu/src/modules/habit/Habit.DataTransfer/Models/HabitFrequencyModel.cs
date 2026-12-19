namespace Habit.DataTransfer.Models;

public sealed record HabitFrequencyModel(
    string Type,
    int TimesPerPeriod,
    IReadOnlyList<DayOfWeek> WeekDays
);
