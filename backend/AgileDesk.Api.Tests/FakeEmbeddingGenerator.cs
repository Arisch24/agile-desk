using Microsoft.Extensions.AI;

namespace AgileDesk.Api.Tests;

// Hashed bag-of-words, L2-normalised: texts that share words are close, so retrieval tests mean something.
public class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    private int _calls;
    private Func<string, bool>? _failWhen;
    public int Calls => _calls;
    public int? DimensionsOverride { get; set; }

    public void FailWhen(Func<string, bool>? predicate) => _failWhen = predicate;

    public static float[] Embed(string text, int dims = Kb.Dimensions)
    {
        var v = new float[dims];
        foreach (var word in text.ToLowerInvariant().Split(
                     [' ', '\n', '\r', '\t', '.', ',', '?', '!', ':', ';', '-', '"', '(', ')', '<', '>', '›', '#'],
                     StringSplitOptions.RemoveEmptyEntries))
        {
            var h = 17;
            foreach (var c in word) h = unchecked(h * 31 + c);
            v[(h & int.MaxValue) % dims] += 1;
        }
        var norm = MathF.Sqrt(v.Sum(x => x * x));
        if (norm > 0) for (var i = 0; i < dims; i++) v[i] /= norm;
        else v[0] = 1;
        return v;
    }

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _calls);
        var list = values.ToList();
        if (_failWhen is { } fail && list.Any(fail)) throw new HttpRequestException("Embedding provider unavailable");
        var dims = DimensionsOverride ?? Kb.Dimensions;
        return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(list.Select(t => new Embedding<float>(Embed(t, dims)))));
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
