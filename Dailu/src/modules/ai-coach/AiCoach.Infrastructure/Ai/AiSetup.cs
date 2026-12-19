using System.ClientModel;
using AiCoach.Application.Coach;
using AiCoach.Infrastructure.Options;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using OllamaSharp;
using OpenAI;
using SharedInfrastructure.Options;

namespace AiCoach.Infrastructure.Ai;

internal static class AiSetup
{
    public static IServiceCollection AddAiClients(this IServiceCollection services)
    {
        services.AddValidateOptions<AiOptions>();
        services.AddSingleton<IAiErrorClassifier, AiErrorClassifier>();

        services
            .AddChatClient(sp =>
            {
                var o = sp.GetRequiredService<AiOptions>().Chat;
                return o.Provider switch
                {
                    AiChatOptions.Ollama => new OllamaApiClient(new Uri(o.Endpoint), o.Model),
                    AiChatOptions.OpenAiCompatible => CreateOpenAi(o.Endpoint, o.ApiKey)
                        .GetChatClient(o.Model)
                        .AsIChatClient(),
                    _ => throw new InvalidOperationException(
                        $"Unknown AI provider '{o.Provider}'."
                    ),
                };
            })
            .UseFunctionInvocation(configure: f =>
            {
                f.MaximumIterationsPerRequest = 6; // stops runaway tool loops
                f.IncludeDetailedErrors = false; // never send exception details to the model
            })
            .UseOpenTelemetry() // spans + token metrics in existing OTel setup
            .UseLogging();

        services
            .AddEmbeddingGenerator(sp =>
            {
                var o = sp.GetRequiredService<AiOptions>().Embeddings;
                return o.Provider switch
                {
                    AiChatOptions.Ollama => (IEmbeddingGenerator<string, Embedding<float>>)
                        new OllamaApiClient(new Uri(o.Endpoint), o.Model),
                    AiChatOptions.OpenAiCompatible => CreateOpenAi(o.Endpoint, o.ApiKey)
                        .GetEmbeddingClient(o.Model)
                        .AsIEmbeddingGenerator(),
                    _ => throw new InvalidOperationException(
                        $"Unknown AI provider '{o.Provider}'."
                    ),
                };
            })
            .UseOpenTelemetry();

        return services;
    }

    // takes plain strings so chat and embedding options (two unrelated classes) can both use it
    private static OpenAIClient CreateOpenAi(string endpoint, string? apiKey) =>
        new(
            new ApiKeyCredential(apiKey ?? string.Empty),
            new OpenAIClientOptions { Endpoint = new Uri(endpoint) }
        );
}
