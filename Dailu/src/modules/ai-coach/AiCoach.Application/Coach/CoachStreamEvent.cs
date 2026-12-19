using AiCoach.Domain.Enums;
using StrictId;

namespace AiCoach.Application.Coach;

public sealed record CoachStreamEvent(
    string? Text = null,
    string? Tool = null,
    Id? MessageId = null,
    MessageErrorCode? ErrorCode = null
);

// SSE event names. The Angular page uses the same four strings.
public static class CoachStreamEventTypes
{
    public const string Tool = "tool"; // the model called a tool: show a status line
    public const string Delta = "delta"; // the next piece of the reply text
    public const string Done = "done"; // reply finished and saved
    public const string Error = "error"; // reply failed; ErrorCode says why
}
