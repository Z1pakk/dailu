using AiCoach.Application.Insights;
using AiCoach.Domain.Enums;
using AiCoach.Domain.ValueObjects;
using Microsoft.Extensions.AI;
using StrictId;

namespace AiCoach.UnitTests.Insights;

public class InsightGeneratorTests
{
    private static readonly Id HabitId = Id.NewId();

    private static readonly InsightFacts Facts = new(
        InsightPeriodRange.From(InsightPeriod.Weekly, new DateOnly(2026, 12, 14)),
        [new HabitFact(HabitId, "Read", 7, 4, 6, DayOfWeek.Tuesday, [])]
    );

    private static string Json(string title, string habitId) =>
        $$"""{"title": "{{title}}", "body": "Body", "habitId": "{{habitId}}"}""";

    [Fact]
    public void Parse_When_IdIsKnown_Should_KeepIt()
    {
        var result = InsightGenerator.Parse(Json("Title", HabitId.ToString()), Facts);

        Assert.Equal(HabitId, result.Value!.HabitId);
    }

    [Fact]
    public void Parse_When_IdIsMadeUp_Should_DropIt()
    {
        var result = InsightGenerator.Parse(Json("Title", Id.NewId().ToString()), Facts);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.HabitId);
    }

    [Fact]
    public void Parse_When_WrappedInCodeFence_Should_ReadJson()
    {
        var result = InsightGenerator.Parse($"Sure!\n```json\n{Json("Title", "")}\n```", Facts);

        Assert.Equal("Title", result.Value!.Title);
    }

    [Theory]
    [InlineData("no json here")]
    [InlineData("{ broken }")]
    [InlineData("""{"title": " ", "body": "Body"}""")]
    public void Parse_When_Unusable_Should_Fail(string text)
    {
        Assert.True(InsightGenerator.Parse(text, Facts).IsFailure);
    }

    [Fact]
    public async Task GenerateAsync_When_FirstAnswerIsBad_Should_AskOnceMore()
    {
        using var client = new FakeChatClient("{}", Json("Title", ""));

        var result = await new InsightGenerator(client).GenerateAsync(Facts, default);

        Assert.Equal("Title", result.Value!.Title);
        Assert.Equal(2, client.Calls);
    }

    [Fact]
    public async Task GenerateAsync_When_BothAnswersAreBad_Should_Fail()
    {
        using var client = new FakeChatClient("{}", "{}", Json("Title", ""));

        var result = await new InsightGenerator(client).GenerateAsync(Facts, default);

        Assert.True(result.IsFailure);
        Assert.Equal(2, client.Calls);
    }

    private sealed class FakeChatClient(params string[] answers) : IChatClient
    {
        public int Calls { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(
                new ChatResponse(new ChatMessage(ChatRole.Assistant, answers[Calls++]))
            );

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
