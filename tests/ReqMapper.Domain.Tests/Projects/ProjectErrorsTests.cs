using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Tests.Projects;

public sealed class ProjectErrorsTests
{
    public static TheoryData<ResultError, string, ErrorType, string?, string> Errors => new()
    {
        { ProjectErrors.NameRequired, "Projects.NameRequired", ErrorType.Validation, "Name", "Enter a project name." },
        { ProjectErrors.NameTooLong, "Projects.NameTooLong", ErrorType.Validation, "Name", "The project name can have at most 100 characters." },
        { ProjectErrors.DurationWeeksRequired, "Projects.DurationWeeksRequired", ErrorType.Validation, "DurationWeeks", "Enter the duration in whole weeks from 1 to 104." },
        { ProjectErrors.DurationWeeksOutOfRange, "Projects.DurationWeeksOutOfRange", ErrorType.Validation, "DurationWeeks", "Enter the duration in whole weeks from 1 to 104." },
        { ProjectErrors.ProjectNotFound, "Projects.ProjectNotFound", ErrorType.NotFound, null, "This project no longer exists." },
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public void Each_error_has_the_code_type_target_and_message_of_the_plan(
        ResultError error, string code, ErrorType type, string? target, string message)
    {
        error.Code.ShouldBe(code);
        error.Type.ShouldBe(type);
        error.Target.ShouldBe(target);
        error.Message.ShouldBe(message);
    }
}
