using Microsoft.Extensions.Options;

namespace ReqMapper.Api.Telemetry;

internal sealed class TelemetryOptionsValidator : IValidateOptions<TelemetryOptions>
{
    public ValidateOptionsResult Validate(string? name, TelemetryOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.OtlpEndpoint))
        {
            return ValidateOptionsResult.Success;
        }

        string setting = $"{TelemetryOptions.SectionName}:{nameof(TelemetryOptions.OtlpEndpoint)}";
        if (!Uri.TryCreate(options.OtlpEndpoint, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return ValidateOptionsResult.Fail($"{setting} must be an absolute http or https URL, or empty to turn tracing off.");
        }

        if (uri.UserInfo.Length > 0 || uri.Query.Length > 0)
        {
            return ValidateOptionsResult.Fail($"{setting} must not contain user information or a query string.");
        }

        return ValidateOptionsResult.Success;
    }
}
