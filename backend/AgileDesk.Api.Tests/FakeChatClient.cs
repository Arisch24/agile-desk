using Microsoft.Extensions.AI;

namespace AgileDesk.Api.Tests;

// Scripted per Ticket subject so tests don't interfere. Unscripted Tickets fail, like an LLM outage:
// they stay Untriaged and nothing else in the suite depends on Triage.
public class FakeChatClient : IChatClient
{
    private readonly Dictionary<string, Func<int, string>> _scripts = new();
    private readonly Dictionary<string, int> _calls = new();
    private readonly Dictionary<string, Func<int, string>> _suggestScripts = new();
    private readonly Dictionary<string, int> _suggestCalls = new();
    // A client built for a rejected key: every call fails like a provider 400.
    public bool Rejecting { get; init; }
    public List<IList<ChatMessage>> Prompts { get; } = [];

    // Same idea for Suggested Replies, kept apart so a Ticket's Triage call never uses up a suggestion script.
    public void WhenSuggest(string subject, Func<int, string> script)
    {
        lock (_scripts) _suggestScripts[subject] = script;
    }

    public int SuggestCalls(string subject)
    {
        lock (_scripts) return _suggestCalls.GetValueOrDefault(subject);
    }

    // Called with the 1-based attempt number; return the raw model text or throw.
    public void When(string subject, Func<int, string> script)
    {
        lock (_scripts) _scripts[subject] = script;
    }

    public int Calls(string subject)
    {
        lock (_scripts) return _calls.GetValueOrDefault(subject);
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        var user = list.Last().Text;
        if (Rejecting) throw new HttpRequestException("API key not valid");
        if (user == SettingsEndpoints.Probe) return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
        if (list[0].Text.Contains(Suggesting.SystemMarker))
        {
            Func<int, string>? suggest;
            int n;
            lock (_scripts)
            {
                lock (Prompts) Prompts.Add(list);
                var key = _suggestScripts.Keys.FirstOrDefault(k => user.Contains($"Subject: {k}"));
                suggest = key is null ? null : _suggestScripts[key];
                n = key is null ? 0 : _suggestCalls[key] = _suggestCalls.GetValueOrDefault(key) + 1;
            }
            if (suggest is null) throw new HttpRequestException("LLM unavailable");
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, suggest(n))));
        }
        Func<int, string>? script;
        int attempt;
        lock (_scripts)
        {
            lock (Prompts) Prompts.Add(list);
            var key = _scripts.Keys.FirstOrDefault(k => user.Contains($"Subject: {k}"));
            script = key is null ? null : _scripts[key];
            attempt = key is null ? 0 : _calls[key] = _calls.GetValueOrDefault(key) + 1;
        }
        if (script is null) throw new HttpRequestException("LLM unavailable");
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, script(attempt))));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
