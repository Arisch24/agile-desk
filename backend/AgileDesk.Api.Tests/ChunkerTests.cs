namespace AgileDesk.Api.Tests;

public class ChunkerTests
{
    [Fact]
    public void Headings_split_sections_and_prefix_the_embedded_text_only()
    {
        var chunks = Chunker.Split("Refunds", "Intro text.\n\n## Timing\nFive days.\n\n## Cards\nAny card.", 1200, 0);

        Assert.Equal(3, chunks.Count);
        Assert.Equal("Intro text.", chunks[0].Text);
        Assert.Equal("Refunds\n\nIntro text.", chunks[0].EmbedText);
        Assert.Equal("Five days.", chunks[1].Text);
        Assert.StartsWith("Refunds › Timing\n\n", chunks[1].EmbedText);
        Assert.StartsWith("Refunds › Cards\n\n", chunks[2].EmbedText);
    }

    [Fact]
    public void Plain_text_without_headings_is_one_section_and_every_chunk_fits()
    {
        var body = string.Join("\n\n", Enumerable.Range(0, 30).Select(i => $"Paragraph {i}: " + new string('x', 150)));

        var chunks = Chunker.Split("T", body, 500, 100);

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, c => Assert.InRange(c.Text.Length, 1, 500));
        Assert.All(chunks, c => Assert.DoesNotContain("›", c.EmbedText));
    }

    [Fact]
    public void An_overlong_paragraph_is_cut_and_the_next_chunk_repeats_a_tail()
    {
        var sentence = "This sentence is exactly forty chars. ";
        var body = string.Concat(Enumerable.Repeat(sentence, 40)).Trim();

        var chunks = Chunker.Split("T", body, 300, 80);

        Assert.True(chunks.Count > 3);
        Assert.All(chunks, c => Assert.True(c.Text.Length <= 300));
        Assert.All(chunks.Take(chunks.Count - 1), c => Assert.EndsWith(".", c.Text)); // cut at a sentence end
    }

    [Fact]
    public void Overlap_carries_the_end_of_the_previous_chunk_within_a_section()
    {
        var chunks = Chunker.Split("T", "alpha beta gamma delta epsilon zeta\n\neta theta iota kappa lambda mu", 45, 20);

        Assert.Equal(2, chunks.Count);
        Assert.Contains("epsilon zeta", chunks[1].Text.Split("\n\n")[0]);
        Assert.EndsWith("lambda mu", chunks[1].Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\n  ")]
    [InlineData("# Only a heading")]
    public void Empty_bodies_make_no_chunks(string body) =>
        Assert.Empty(Chunker.Split("T", body, 1200, 200));
}
