using Habit.DataTransfer.Enums;
using StrictId;

namespace Habit.DataTransfer.Models;

public class HabitModel
{
    public required Id<HabitModel> Id { get; set; }

    public required string Name { get; set; }

    public required HabitType Type { get; set; }

    public HabitTargetModel? Target { get; set; }
    public HabitFrequencyModel? Frequency { get; set; }
    public string? Status { get; set; } // HabitStatus.ToString()
    public bool IsArchived { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
