using System.Net;
using AiCoach.Domain.Entities;
using AiCoach.Domain.Enums;

namespace AiCoach.Application.Coach;

public static class CoachErrors
{
    // Provider SDK exceptions first (Infrastructure knows those), then plain .NET ones.
    public static MessageErrorCode Map(Exception ex, IAiErrorClassifier provider) =>
        provider.Classify(ex)
        ?? ex switch
        {
            HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } =>
                MessageErrorCode.RateLimited,
            HttpRequestException or TimeoutException or OperationCanceledException =>
                MessageErrorCode.ProviderUnavailable,
            _ => MessageErrorCode.Unknown,
        };

    public const int MaxDetailLength = ConversationMessageEntity.ErrorDetailMaxLength;

    public static string Detail(Exception ex)
    {
        var detail = $"{ex.GetType().Name}: {ex.Message}";
        if (detail.Length > MaxDetailLength)
        {
            detail = detail[..MaxDetailLength];
        }

        return detail;
    }
}
