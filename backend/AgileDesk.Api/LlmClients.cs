using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;

namespace AgileDesk.Api;

public delegate (IChatClient Chat, IEmbeddingGenerator<string, Embedding<float>> Embedder) LlmClientBuilder(
    string apiKey, IConfiguration config);

// The one place that knows which LLM key is in force. No key means no clients, so Tickets stay
// Untriaged and suggestions are off. Clients are cached per key; Invalidate() drops them (key rotation).
public class LlmClients(
    IConfiguration config, LlmClientBuilder build, IServiceScopeFactory scopes, IDataProtectionProvider protection)
{
    public const string SettingKey = "Llm:ApiKey";
    private const string Purpose = "AgileDesk.Settings.LlmApiKey";

    // The Admin-set key lives encrypted in AppSettings. Read lazily (never at startup, so build-time OpenAPI stays
    // DB-free) and cached until Invalidate(). shortcut: in-process cache assumes one instance (Render free tier).
    private string? _dbKey;
    private bool _dbKeyLoaded;

    private readonly object _gate = new();
    private (string Key, IChatClient Chat, IEmbeddingGenerator<string, Embedding<float>> Embedder)? _cached;

    private string? Key => DbKey() ?? EnvKey;

    public string? CurrentKey() => Key;

    public string? EnvKey => config["Llm:ApiKey"] is { Length: > 0 } k && !string.IsNullOrWhiteSpace(k) ? k : null;

    public string Protect(string apiKey) => protection.CreateProtector(Purpose).Protect(apiKey);

    private string? DbKey()
    {
        lock (_gate)
        {
            if (_dbKeyLoaded) return _dbKey;
            try
            {
                using var scope = scopes.CreateScope();
                var stored = scope.ServiceProvider.GetRequiredService<AppDbContext>().AppSettings
                    .AsNoTracking().Where(x => x.Key == SettingKey).Select(x => x.Value).FirstOrDefault();
                _dbKey = stored is null ? null : protection.CreateProtector(Purpose).Unprotect(stored);
                _dbKeyLoaded = true;
            }
            catch (Exception) // DB down or an unreadable value: use the env key now, try again next call
            {
                return null;
            }
            return _dbKey;
        }
    }

    public IChatClient? Chat() => Get()?.Chat;

    public IEmbeddingGenerator<string, Embedding<float>>? Embedder() => Get()?.Embedder;

    public void Invalidate() { lock (_gate) { _cached = null; _dbKeyLoaded = false; _dbKey = null; } }

    public (IChatClient Chat, IEmbeddingGenerator<string, Embedding<float>> Embedder) BuildFor(string apiKey) => build(apiKey, config);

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
