namespace AiCoach.Domain.Enums;

/// <summary>How much time one insight looks back on. A new value also needs its dates in
/// InsightPeriodRange, its planned counts in InsightFactsBuilder and its text in InsightPrompt.</summary>
public enum InsightPeriod
{
    None = 0,
    Weekly = 1,
}
