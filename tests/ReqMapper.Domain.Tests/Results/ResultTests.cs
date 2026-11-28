using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Tests.Results;

public sealed class ResultTests
{
    private static readonly ResultError _error = new("Test.Failed", "It failed.", ErrorType.Failure);

    [Fact]
    public void Success_has_no_errors()
    {
        Result result = Result.Success();

        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Failure_keeps_its_errors_in_order()
    {
        ResultError other = new("Test.Other", "Other.", ErrorType.Validation, "Name");

        Result result = Result.Failure([_error, other]);

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldBe([_error, other]);
    }

    [Fact]
    public void Failure_without_errors_is_a_programmer_error()
    {
        Should.Throw<ArgumentException>(() => Result.Failure([]));
        Should.Throw<ArgumentException>(() => Result.Failure<int>([]));
    }

    [Fact]
    public void Success_with_a_value_exposes_the_value()
    {
        Result<string> result = Result.Success("hello");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe("hello");
        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Failure_with_a_value_type_exposes_the_error_and_no_value()
    {
        Result<int> result = Result.Failure<int>(_error);

        result.IsFailure.ShouldBeTrue();
        result.Errors.ShouldBe([_error]);
        Should.Throw<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Success_with_a_null_value_is_a_programmer_error()
    {
        string? nothing = null;

        Should.Throw<ArgumentNullException>(() => Result.Success(nothing));
    }
}
