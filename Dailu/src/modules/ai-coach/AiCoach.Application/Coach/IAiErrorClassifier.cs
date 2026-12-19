using AiCoach.Domain.Enums;

namespace AiCoach.Application.Coach;

// Knows the exception types of the provider SDKs (OpenAI/Groq, ...). Implemented in
// Infrastructure, next to AiSetup, so Application never references a provider package.
public interface IAiErrorClassifier
{
    // null = not a provider exception it knows; CoachErrors.Map decides then
    MessageErrorCode? Classify(Exception ex);
}
