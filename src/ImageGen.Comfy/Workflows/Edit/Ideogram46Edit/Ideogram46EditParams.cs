using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ImageGen.Comfy.Edit.Ideogram46Edit;

/// <summary>Ideogram 4.6 edit parameters: the guidance-free sampler and 4.6 schedule profile, the working-resolution
/// budget (the edit-quality tier overrides it per request), the cap on extra references, the magic-prompt pass, and the
/// snapback that restores unedited pixels from the source.</summary>
public sealed record Ideogram46EditParams : IIdeogram46Params
{
    [JsonPropertyName(WorkflowParamKeys.Steps)]
    [Range(ParamBounds.StepsMin, ParamBounds.StepsMax)] public required int Steps { get; init; }
    [JsonPropertyName(WorkflowParamKeys.Sampler)] public required string Sampler { get; init; }
    [JsonPropertyName(WorkflowParamKeys.Mu)]
    [Range(-10.0, 10.0)] public required double Mu { get; init; }
    [JsonPropertyName(WorkflowParamKeys.Std)]
    [Range(0.1, 5.0)] public required double Std { get; init; }
    [JsonPropertyName(WorkflowParamKeys.Alpha)]
    [Range(0.0, 2.0)] public required double Alpha { get; init; }
    [JsonPropertyName(WorkflowParamKeys.Megapixels)]
    [Range(Ideogram46EditWorkflow.MinMegapixels, Ideogram46EditWorkflow.MaxMegapixels)] public required double Megapixels { get; init; }
    [JsonPropertyName(WorkflowParamKeys.ReferenceMax)]
    [Range(0, Ideogram46EditWorkflow.MaxExtraReferences)] public required int ReferenceMax { get; init; }

    [JsonPropertyName(WorkflowParamKeys.MagicPrompt)] public required bool MagicPrompt { get; init; }
    [JsonPropertyName(WorkflowParamKeys.MagicPromptLora)] public string? MagicPromptLora { get; init; }
    [JsonPropertyName(WorkflowParamKeys.MagicPromptMaxLength)]
    [Range(1, 32768)] public required int MagicPromptMaxLength { get; init; }
    [JsonPropertyName(WorkflowParamKeys.MagicPromptTemperature)]
    [Range(0.0, 2.0)] public required double MagicPromptTemperature { get; init; }
    [JsonPropertyName(WorkflowParamKeys.MagicPromptTopK)]
    [Range(0, 1000)] public required int MagicPromptTopK { get; init; }
    [JsonPropertyName(WorkflowParamKeys.MagicPromptTopP)]
    [Range(0.0, 1.0)] public required double MagicPromptTopP { get; init; }

    [JsonPropertyName(WorkflowParamKeys.Snapback)] public required bool Snapback { get; init; }
    [JsonPropertyName(WorkflowParamKeys.SnapbackThreshold)]
    [Range(0.0, 255.0)] public required double SnapbackThreshold { get; init; }
    [JsonPropertyName(WorkflowParamKeys.SnapbackBlur)]
    [Range(0.0, 64.0)] public required double SnapbackBlur { get; init; }
    [JsonPropertyName(WorkflowParamKeys.SnapbackFeather)]
    [Range(0.0, 512.0)] public required double SnapbackFeather { get; init; }
    [JsonPropertyName(WorkflowParamKeys.SnapbackShadeMatch)] public required bool SnapbackShadeMatch { get; init; }

    [JsonPropertyName(WorkflowParamKeys.Seed)] [SeedRange] public long Seed { get; init; }
}
