using PlanForge.Agents.Agents.IntakeChecker;

namespace PlanForge.Agents.Tests.Agents.IntakeChecker;

public sealed class IntakeTextTests
{
    [Fact]
    public void Control_characters_become_spaces()
    {
        IntakeText.Clean("one\ntwo\u0007three", 100).ShouldBe("one two three");
    }

    [Theory]
    [InlineData("‮")]
    [InlineData("​")]
    [InlineData("⁦")]
    public void Unicode_format_characters_are_removed_so_text_cannot_be_disguised(string format)
    {
        IntakeText.Clean($"report{format}fdp.exe", 100).ShouldBe("report fdp.exe");
    }
}
