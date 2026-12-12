using System.ComponentModel.DataAnnotations;

namespace AiCoach.Infrastructure.Options;

public class AiEmbeddingOptions
{
    [Required]
    public string Provider { get; init; } = AiChatOptions.Ollama;

    [Required]
    public string Endpoint { get; init; } = string.Empty;

    [Required]
    public string Model { get; init; } = string.Empty;
    public string? ApiKey { get; init; } = string.Empty;

    [Range(1, 4096)]
    public int Dimensions { get; set; } = 768;
}
