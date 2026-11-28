using Microsoft.Extensions.Options;

namespace ReqMapper.Infrastructure.Ownership;

public sealed class OwnershipOptionsValidator : IValidateOptions<OwnershipOptions>
{
    public ValidateOptionsResult Validate(string? name, OwnershipOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options.BuiltInUserId == Guid.Empty
            ? ValidateOptionsResult.Fail(
                $"{OwnershipOptions.SectionName}:{nameof(OwnershipOptions.BuiltInUserId)} must be a non-empty GUID.")
            : ValidateOptionsResult.Success;
    }
}
