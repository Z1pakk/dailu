using Microsoft.Extensions.AI;

namespace AiCoach.Application.Coach.Tools;

// One tool the model can call. Each implementation also has a `public const string Name`,
// so the prompt and other descriptions can refer to it without repeating the string.
public interface ICoachTool
{
    AITool Create();
}
