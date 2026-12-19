using System.ClientModel;
using AiCoach.Application.Coach;
using AiCoach.Domain.Enums;

namespace AiCoach.Infrastructure.Ai;

internal sealed class AiErrorClassifier : IAiErrorClassifier
{
    public MessageErrorCode? Classify(Exception ex) =>
        ex switch
        {
            // OpenAI SDK (Groq and other OpenAI-compatible APIs)
            ClientResultException { Status: 429 } => MessageErrorCode.RateLimited,
            ClientResultException => MessageErrorCode.ProviderUnavailable,
            // OllamaSharp throws HttpRequestException, a BCL type: CoachErrors.Map handles it
            _ => null,
        };
}
