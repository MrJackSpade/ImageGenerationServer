using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ImageGen.Comfy.Generation.Ideogram46;

/// <summary>Ideogram 4.6 text-to-image parameters: the shared txt2img knobs, the 4.6 schedule profile (mu, std and the
/// resolution shift alpha), and the magic-prompt pass.</summary>
public sealed record Ideogram46Params : Txt2ImgParams, IIdeogram46Params
{
    [JsonPropertyName(WorkflowParamKeys.Mu)]
    [Range(-10.0, 10.0)] public required double Mu { get; init; }
    [JsonPropertyName(WorkflowParamKeys.Std)]
    [Range(0.1, 5.0)] public required double Std { get; init; }
    [JsonPropertyName(WorkflowParamKeys.Alpha)]
    [Range(0.0, 2.0)] public required double Alpha { get; init; }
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
}
