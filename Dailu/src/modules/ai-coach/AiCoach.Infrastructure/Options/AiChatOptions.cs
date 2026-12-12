using System.ComponentModel.DataAnnotations;

namespace AiCoach.Infrastructure.Options;

public class AiChatOptions
{
    public const string Ollama = "ollama";
    public const string OpenAiCompatible = "openai-compatible";

    [Required]
    public string Provider { get; init; } = Ollama;

    [Required]
    public string Endpoint { get; init; } = string.Empty;

    [Required]
    public string Model { get; init; } = string.Empty;
    public string? ApiKey { get; init; } = string.Empty;
}
