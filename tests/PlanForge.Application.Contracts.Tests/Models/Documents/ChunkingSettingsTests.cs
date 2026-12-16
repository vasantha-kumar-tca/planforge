using PlanForge.Application.Contracts.Models.Documents;

namespace PlanForge.Application.Contracts.Tests.Models.Documents;

public sealed class ChunkingSettingsTests
{
    [Fact]
    public void Valid_numbers_are_kept()
    {
        var settings = new ChunkingSettings(1_000, 200);

        settings.CharacterBudget.ShouldBe(1_000);
        settings.OverlapCharacters.ShouldBe(200);
    }

    [Fact]
    public void An_overlap_of_zero_is_allowed()
    {
        new ChunkingSettings(1_000, 0).OverlapCharacters.ShouldBe(0);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(1_000, -1)]
    [InlineData(1_000, 250)]
    [InlineData(1_000, 900)]
    public void Impossible_numbers_are_rejected(int budget, int overlap)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new ChunkingSettings(budget, overlap));
    }
}
