using System.Globalization;
using System.Text.Json;
using AiCoach.Domain.ValueObjects;
using Microsoft.Extensions.AI;
using SharedKernel.ResultPattern;
using StrictId;

namespace AiCoach.Application.Insights;

public sealed record GeneratedInsight(
    string Title,
    string Body,
    Id? HabitId, // the habit the tip is about
    IReadOnlyDictionary<Id, string> HabitTexts // by habit id; a habit the model left out is missing
);

/// <summary>
/// Facts in, checked insight out. Asks a second time when the answer is unusable: small models
/// sometimes leave a field out. Provider exceptions go to the caller.
/// </summary>
public sealed class InsightGenerator(IChatClient chatClient)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<Result<GeneratedInsight>> GenerateAsync(
        InsightFacts facts,
        CancellationToken ct
    )
    {
        var first = await AskAsync(facts, ct);
        if (first.IsSuccess)
        {
            return first;
        }

        return await AskAsync(facts, ct);
    }

    private async Task<Result<GeneratedInsight>> AskAsync(InsightFacts facts, CancellationToken ct)
    {
        var response = await chatClient.GetResponseAsync(
            [
                new ChatMessage(ChatRole.System, InsightPrompt.System),
                new ChatMessage(ChatRole.User, InsightPrompt.RenderFacts(facts)),
            ],
            // plain JSON mode: works on Ollama and on every Groq model, unlike JSON schemas
            new ChatOptions { ResponseFormat = ChatResponseFormat.Json },
            ct
        );

        return Parse(response.Text, facts);
    }

    public static Result<GeneratedInsight> Parse(string text, InsightFacts facts)
    {
        // some models still wrap the object in prose or a code fence
        var start = text.IndexOf('{', StringComparison.Ordinal);
        var end = text.LastIndexOf('}');
        if (start < 0 || end < start)
        {
            return Result<GeneratedInsight>.Failure("The model returned no JSON object.");
        }

        InsightJson? json;
        try
        {
            json = JsonSerializer.Deserialize<InsightJson>(text[start..(end + 1)], JsonOptions);
        }
        catch (JsonException)
        {
            return Result<GeneratedInsight>.Failure("The model returned invalid JSON.");
        }

        if (string.IsNullOrWhiteSpace(json?.Title) || string.IsNullOrWhiteSpace(json.Body))
        {
            return Result<GeneratedInsight>.Failure("The model returned no title or no body.");
        }

        return Result<GeneratedInsight>.Success(
            new GeneratedInsight(
                json.Title,
                json.Body,
                FindHabit(json.TipHabit, facts)?.HabitId,
                HabitTexts(json.Habits, facts)
            )
        );
    }

    // a missing or broken item costs only its own text, never the whole insight
    private static Dictionary<Id, string> HabitTexts(JsonElement? items, InsightFacts facts)
    {
        var texts = new Dictionary<Id, string>();
        if (items is not { ValueKind: JsonValueKind.Array } list)
        {
            return texts;
        }

        foreach (var item in list.EnumerateArray())
        {
            if (
                item.ValueKind != JsonValueKind.Object
                || !item.TryGetProperty("habit", out var number)
                || !item.TryGetProperty("text", out var text)
                || text.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(text.GetString())
            )
            {
                continue;
            }

            var habit = FindHabit(number, facts);
            if (habit is not null)
            {
                texts.TryAdd(habit.HabitId, text.GetString()!);
            }
        }

        return texts;
    }

    // the number from the prompt's list, as 2 or "2"; anything else is no habit
    private static HabitFact? FindHabit(JsonElement? value, InsightFacts facts)
    {
        if (
            value is not { ValueKind: JsonValueKind.Number or JsonValueKind.String } element
            || !int.TryParse(element.ToString(), CultureInfo.InvariantCulture, out var number)
            || number < 1
            || number > facts.Habits.Count
        )
        {
            return null;
        }

        return facts.Habits[number - 1];
    }

    private sealed record InsightJson(
        string? Title,
        string? Body,
        JsonElement? TipHabit,
        JsonElement? Habits
    );
}
