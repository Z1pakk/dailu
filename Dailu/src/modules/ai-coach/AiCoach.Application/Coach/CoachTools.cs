using AiCoach.Application.Coach.Tools;
using Microsoft.Extensions.AI;

namespace AiCoach.Application.Coach;

// Collects every registered ICoachTool. A new tool is a new class + one line in Setup.cs;
// this class never changes.
public sealed class CoachTools(IEnumerable<ICoachTool> tools)
{
    public IList<AITool> All() => [.. tools.Select(t => t.Create())];
}
