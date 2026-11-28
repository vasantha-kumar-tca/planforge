using ReqMapper.Domain.Results;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Domain.Tests.SkillAliases;

public sealed class SkillAliasErrorsTests
{
    public static TheoryData<ResultError, string, ErrorType, string> NonValidationErrors => new()
    {
        { SkillAliasErrors.NotSuggested, "SkillAliases.NotSuggested", ErrorType.Conflict, "Only a suggested group can be confirmed or rejected." },
        { SkillAliasErrors.RejectedGroupNotEditable, "SkillAliases.RejectedGroupNotEditable", ErrorType.Conflict, "A rejected group cannot be edited." },
        { SkillAliasErrors.GroupNotFound, "SkillAliases.GroupNotFound", ErrorType.NotFound, "This alias group no longer exists." },
        { SkillAliasErrors.LlmNotConfigured, "SkillAliases.LlmNotConfigured", ErrorType.Unavailable, "Suggestions need an AI model, and none is configured. You can still create groups by hand." },
        { SkillAliasErrors.LlmUnavailable, "SkillAliases.LlmUnavailable", ErrorType.Unavailable, "The AI model did not respond. Try again later." },
        { SkillAliasErrors.InvalidModelResponse, "SkillAliases.InvalidModelResponse", ErrorType.Unavailable, "The AI model gave an answer that could not be used. Try again." },
    };

    [Theory]
    [MemberData(nameof(NonValidationErrors))]
    public void Each_error_has_the_code_type_and_message_of_the_plan(
        ResultError error, string code, ErrorType type, string message)
    {
        error.Code.ShouldBe(code);
        error.Type.ShouldBe(type);
        error.Message.ShouldBe(message);
        error.Target.ShouldBeNull();
    }

    [Fact]
    public void The_validation_errors_name_their_field()
    {
        SkillAliasErrors.AliasesRequired.Target.ShouldBe("Aliases");
        SkillAliasErrors.AliasesRequired.Type.ShouldBe(ErrorType.Validation);
        SkillAliasErrors.TooManyAliases.Target.ShouldBe("Aliases");
        SkillAliasErrors.TooManyAliases.Message.ShouldBe("A group can have at most 20 aliases.");
        SkillAliasErrors.AliasTarget(3).ShouldBe("Aliases[3]");
    }
}
