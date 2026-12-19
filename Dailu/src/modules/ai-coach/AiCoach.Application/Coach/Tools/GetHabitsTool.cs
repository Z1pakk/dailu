using AiCoach.Application.IntegratedServices;
using Microsoft.Extensions.AI;

namespace AiCoach.Application.Coach.Tools;

public sealed class GetHabitsTool(IHabitLookupService habits) : ICoachTool
{
    public const string Name = "get_habits";

    public AITool Create() =>
        AIFunctionFactory.Create(
            RunAsync,
            Name,
            "Lists the user's habits with id, name, type, target and frequency. Call this first to find habit ids."
        );

    private async Task<object> RunAsync(CancellationToken ct) => await habits.GetAllAsync(ct);
}
