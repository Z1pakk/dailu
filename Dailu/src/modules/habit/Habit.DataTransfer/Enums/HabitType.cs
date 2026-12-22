namespace Habit.DataTransfer.Enums;

/// <summary>
/// Same values as <c>Habit.Domain.Enums.HabitType</c>, so other modules don't depend on the
/// domain. Keep both in step: the service casts one to the other.
/// </summary>
public enum HabitType
{
    None = 0,
    Binary = 1,
    Measurable = 2,
}
