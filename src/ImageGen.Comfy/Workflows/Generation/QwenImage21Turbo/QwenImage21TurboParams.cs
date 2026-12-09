using System.Text.Json.Serialization;

namespace ImageGen.Comfy.Generation.QwenImage21Turbo;

/// <summary>Qwen-Image 2.1 Turbo text-to-image parameters: the shared txt2img knobs plus the checkpoint's literal sigma
/// schedule. The schedule, not the scheduler name, decides the noise levels; <c>steps</c> must match it.</summary>
public sealed record QwenImage21TurboParams : Txt2ImgParams
{
    [JsonPropertyName(WorkflowParamKeys.Sigmas)] public required string Sigmas { get; init; }
}
