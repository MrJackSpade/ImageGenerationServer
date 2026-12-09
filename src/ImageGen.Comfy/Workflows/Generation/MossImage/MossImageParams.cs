using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ImageGen.Comfy.Generation.MossImage;

/// <summary>MOSS-Image parameters: the shared txt2img knobs plus the skip-layer guidance the model's authors tune it
/// with — which single-stream blocks the negative branch skips, and over what fraction of the schedule.</summary>
public sealed record MossImageParams : Txt2ImgParams
{
    [JsonPropertyName(WorkflowParamKeys.SlgLayers)] public required string SlgLayers { get; init; }
    [JsonPropertyName(WorkflowParamKeys.SlgStart)]
    [Range(0.0, 1.0)] public required double SlgStart { get; init; }
    [JsonPropertyName(WorkflowParamKeys.SlgEnd)]
    [Range(0.0, 1.0)] public required double SlgEnd { get; init; }
}
