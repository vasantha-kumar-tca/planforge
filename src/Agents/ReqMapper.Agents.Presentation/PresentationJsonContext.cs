using System.Text.Json.Serialization;
using ReqMapper.Agents.Presentation.Narrative;

namespace ReqMapper.Agents.Presentation;

/// <summary>
/// Source-generated serialisation of the narrative the model writes. Strict on purpose: a missing member or a null where the record forbids one makes
/// the answer unusable. The same context produces the JSON schema sent to the model.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(DeckNarrative))]
internal sealed partial class PresentationJsonContext : JsonSerializerContext;
