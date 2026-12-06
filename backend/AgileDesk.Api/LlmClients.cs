using Microsoft.Extensions.AI;

namespace AgileDesk.Api;

public delegate (IChatClient Chat, IEmbeddingGenerator<string, Embedding<float>> Embedder) LlmClientBuilder(
    string apiKey, IConfiguration config);

// The one place that knows which LLM key is in force. No key means no clients, so Tickets stay
// Untriaged and suggestions are off. Clients are cached per key; Invalidate() drops them (key rotation).
public class LlmClients(IConfiguration config, LlmClientBuilder build)
{
    private readonly object _gate = new();
    private (string Key, IChatClient Chat, IEmbeddingGenerator<string, Embedding<float>> Embedder)? _cached;

    private string? Key => config["Llm:ApiKey"] is { Length: > 0 } k && !string.IsNullOrWhiteSpace(k) ? k : null;

    public IChatClient? Chat() => Get()?.Chat;

    public IEmbeddingGenerator<string, Embedding<float>>? Embedder() => Get()?.Embedder;

    public void Invalidate() { lock (_gate) _cached = null; }

    private (string Key, IChatClient Chat, IEmbeddingGenerator<string, Embedding<float>> Embedder)? Get()
    {
        if (Key is not { } key) return null;
        lock (_gate)
        {
            if (_cached is { } c && c.Key == key) return c;
            var (chat, embedder) = build(key, config);
            return _cached = (key, chat, embedder);
        }
    }

    // Gemini through its OpenAI-compatible endpoint (endpoint and models come from config).
    public static (IChatClient, IEmbeddingGenerator<string, Embedding<float>>) BuildOpenAiCompatible(string apiKey, IConfiguration cfg)
    {
        var options = new OpenAI.OpenAIClientOptions { Endpoint = new Uri(cfg["Llm:Endpoint"]!) };
        var client = new OpenAI.OpenAIClient(new System.ClientModel.ApiKeyCredential(apiKey), options);
        return (client.GetChatClient(cfg["Llm:Model"]!).AsIChatClient(),
            client.GetEmbeddingClient(cfg["Llm:EmbeddingModel"] ?? "gemini-embedding-001").AsIEmbeddingGenerator());
    }
}
