using System.Text.Json.Serialization;
using OriginalCircuit.Mech.GLTF.Schema;

namespace OriginalCircuit.Mech.GLTF;

/// <summary>
/// The System.Text.Json source-generation context for the glTF document model. Using a generated
/// <see cref="JsonSerializerContext"/> (rather than reflection) makes the writer and reader work
/// under NativeAOT and trimming. Property naming (camelCase) and null-omission are baked in here;
/// the encoder and indentation are applied per-call via the <see cref="System.Text.Json.Utf8JsonWriter"/>.
/// Open-ended <c>extras</c> are modelled as <see cref="System.Text.Json.Nodes.JsonNode"/>, whose
/// built-in converter is itself AOT-safe.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GltfRoot))]
internal sealed partial class GltfJsonContext : JsonSerializerContext;
