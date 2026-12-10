using System.ComponentModel.DataAnnotations;
using SharedKernel.Options;

namespace Search.Application.Features.Search;

/// <summary>
/// Tuning values for the hybrid (text + semantic) search.
/// </summary>
public class SearchOptions : IOptions
{
    public string SectionName => "Ai:Search";

    /// <summary>
    /// Semantic leg cutoff (cosine similarity). Depends on the embedding model, so re-tune it when the model changes.
    /// </summary>
    [Range(0.0, 1.0)]
    public double MinSimilarity { get; init; } = 0.6;

    /// <summary>
    /// Text leg cutoff (trigram word similarity). Does not depend on the embedding model.
    /// </summary>
    [Range(0.0, 1.0)]
    public double MinWordSimilarity { get; init; } = 0.3;

    /// <summary>
    /// Queries shorter than this use the text leg only.
    /// </summary>
    [Range(1, 200)]
    public int MinSemanticQueryLength { get; init; } = 3;

    /// <summary>
    /// How many candidates each leg returns before fusion.
    /// </summary>
    [Range(1, 1000)]
    public int PerLegLimit { get; init; } = 20;

    /// <summary>
    /// Reciprocal rank fusion constant. 60 is the standard value.
    /// </summary>
    [Range(1, 1000)]
    public int RrfK { get; init; } = 60;
}
