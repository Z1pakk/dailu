using System.ComponentModel.DataAnnotations;
using SharedKernel.Options;

namespace AiCoach.Infrastructure.Options;

public class AiOptions : IOptions
{
    public string SectionName => "Ai";

    [Required]
    public AiChatOptions Chat { get; init; } = new();

    [Required]
    public AiEmbeddingOptions Embeddings { get; init; } = new();
}
