using Microsoft.Extensions.DependencyInjection;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class LlmClientsTests(ApiFactory factory)
{
    [Fact]
    public void Clients_are_built_from_the_configured_key_and_cached()
    {
        var llm = factory.Services.GetRequiredService<LlmClients>();

        Assert.Same(llm.Chat(), llm.Chat());
        Assert.NotNull(llm.Embedder());
        Assert.Contains("test-key", factory.BuiltWithKeys);
    }

    [Fact]
    public void Without_a_key_there_are_no_clients()
    {
        var host = factory.WithWebHostBuilder(b => b.UseSetting("Llm:ApiKey", ""));
        var llm = host.Services.GetRequiredService<LlmClients>();

        Assert.Null(llm.Chat());
        Assert.Null(llm.Embedder());
    }

    [Fact]
    public void Invalidate_rebuilds_the_clients()
    {
        var llm = factory.Services.GetRequiredService<LlmClients>();
        var before = factory.BuiltWithKeys.Count;
        llm.Chat();
        llm.Invalidate();
        llm.Chat();

        Assert.True(factory.BuiltWithKeys.Count > before);
    }
}
