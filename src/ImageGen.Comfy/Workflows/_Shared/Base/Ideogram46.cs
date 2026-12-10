using ImageGen.Application.Rendering;

namespace ImageGen.Comfy;

/// <summary>The prompt and schedule settings both Ideogram 4.6 graphs (generation and edit) read. Each graph's
/// parameter record implements this, so the shared graph pieces in <see cref="Ideogram46Graph"/> take one typed
/// contract instead of the two records separately.</summary>
public interface IIdeogram46Params
{
    /// <summary>Rewrite the prompt with the magic-prompt LoRA before encoding; false sends it to the encoder as written.</summary>
    bool MagicPrompt { get; }

    /// <summary>The magic-prompt LoRA file (a model-ref slot, resolved to a filename before the build). Required only
    /// while <see cref="MagicPrompt"/> is on.</summary>
    string? MagicPromptLora { get; }
    int MagicPromptMaxLength { get; }
    double MagicPromptTemperature { get; }
    int MagicPromptTopK { get; }
    double MagicPromptTopP { get; }

    int Steps { get; }
    double Mu { get; }
    double Std { get; }
    double Alpha { get; }
    string Sampler { get; }
    long Seed { get; }
}

/// <summary>Node ids shared by the Ideogram 4.6 graphs. They follow the official Comfy-Org templates' ids where a node
/// exists there, so an emitted graph reads side by side with the template.</summary>
internal static class Ideogram46Nodes
{
    public const string Model = "1";
    public const string Clip = "2";
    public const string Vae = "3";
    public const string MagicPromptLora = "4";
    public const string MagicPrompt = "7";
    public const string Positive = "9";
    public const string SamplerSelect = "10";
    public const string Noise = "11";
    public const string Guider = "12";
    public const string Sampler = "13";
    public const string Decode = "14";
    public const string Sigmas = "15";
    public const string Latent = "17";
    public const string Save = "18";
}

/// <summary>
/// The graph pieces Ideogram 4.6 generation and editing share: the loader head, the prompt path (magic prompt or the
/// prompt as written), and the guidance-free sampler. Lifted from the official Comfy-Org <c>image_ideogram_4_6_*</c>
/// templates: one diffusion model, <c>BasicGuider</c> (4.6 runs without classifier-free guidance), the 4.6
/// <c>Ideogram4Scheduler</c> profile, <c>SamplerCustomAdvanced</c>.
/// </summary>
internal static class Ideogram46Graph
{
    /// <summary>The magic-prompt LoRA is a text-encoder LoRA only. The template loads it through <c>LoraLoader</c> at
    /// model strength 0 and CLIP strength 1; the model output of that node is unused.</summary>
    private const double MagicPromptLoraModelStrength = 0.0;
    private const double MagicPromptLoraClipStrength = 1.0;

    public static readonly IReadOnlyList<ParamSpec> ScheduleSchema =
    [
        new() { Key = WorkflowParamKeys.Mu, Type = ParamType.Double, Min = -10, Max = 10, Label = "Schedule shift (mu)" },
        new() { Key = WorkflowParamKeys.Std, Type = ParamType.Double, Min = 0.1, Max = 5, Label = "Schedule spread (std)" },
        new() { Key = WorkflowParamKeys.Alpha, Type = ParamType.Double, Min = 0, Max = 2, Label = "Schedule resolution shift (alpha)" },
    ];

    public static readonly IReadOnlyList<ParamSpec> MagicPromptSchema =
    [
        new() { Key = WorkflowParamKeys.MagicPrompt, Type = ParamType.Bool, Label = "Magic prompt",
                Help = "Rewrite the prompt into Ideogram's structured caption before rendering. Off sends it as written — for exact copy, hex codes or a hand-written JSON caption." },
        new() { Key = WorkflowParamKeys.MagicPromptLora, Type = ParamType.String, IsModelRef = true, Label = "Magic prompt LoRA" },
        new() { Key = WorkflowParamKeys.MagicPromptMaxLength, Type = ParamType.Int, Min = 1, Max = 32768, Label = "Magic prompt max tokens" },
        new() { Key = WorkflowParamKeys.MagicPromptTemperature, Type = ParamType.Double, Min = 0, Max = 2, Step = 0.01, Label = "Magic prompt temperature" },
        new() { Key = WorkflowParamKeys.MagicPromptTopK, Type = ParamType.Int, Min = 0, Max = 1000, Label = "Magic prompt top-k" },
        new() { Key = WorkflowParamKeys.MagicPromptTopP, Type = ParamType.Double, Min = 0, Max = 1, Step = 0.01, Label = "Magic prompt top-p" },
    ];

    /// <summary>The diffusion model, the Qwen3-VL encoder (CLIPLoader type "ideogram4" — 4.6 reuses Ideogram 4's
    /// encoder path) and the Flux.2 VAE.</summary>
    public static (Output<Slot.Model> Model, Output<Slot.Clip> Clip, Output<Slot.Vae> Vae) Load(ComfyWorkflowGraph g, ResolvedRequirements req)
    {
        g[Ideogram46Nodes.Model] = ComfyGraph.DiffusionLoaderNode(req.RequiredCheckpoint());
        g[Ideogram46Nodes.Clip] = new CLIPLoader { ClipName = req.TextEncoder(0), Type = ComfyWidgets.ClipType.Ideogram4, Device = ComfyWidgets.Device.Default };
        g[Ideogram46Nodes.Vae] = new VAELoader { VaeName = req.RequiredVae() };
        return (UNETLoader.ModelOut(Ideogram46Nodes.Model), CLIPLoader.ClipOut(Ideogram46Nodes.Clip), VAELoader.VaeOut(Ideogram46Nodes.Vae));
    }

    /// <summary>
    /// The positive conditioning. With the magic prompt on, the LoRA is applied to <paramref name="baseClip"/> (the
    /// bare encoder) for the rewriting pass, and the caption it returns is encoded by <paramref name="encoderClip"/>
    /// — the encoder WITHOUT that LoRA, carrying only the composer's own LoRAs. <paramref name="magicPrompt"/> builds the
    /// rewriting node from the LoRA'd encoder, because generation and editing call it with different inputs.
    /// </summary>
    public static Output<Slot.Conditioning> Encode(
        ComfyWorkflowGraph g,
        IIdeogram46Params p,
        Output<Slot.Model> baseModel,
        Output<Slot.Clip> baseClip,
        Output<Slot.Clip> encoderClip,
        string prompt,
        Func<Output<Slot.Clip>, ComfyNode> magicPrompt)
    {
        if (!p.MagicPrompt)
        {
            g[Ideogram46Nodes.Positive] = new CLIPTextEncode { Text = prompt, Clip = encoderClip };
            return CLIPTextEncode.Out(Ideogram46Nodes.Positive);
        }

        string lora = p.MagicPromptLora is { Length: > 0 } file
            ? file
            : throw new RenderValidationException(
                $"The magic prompt is on but this configuration sets no '{WorkflowParamKeys.MagicPromptLora}'. Set the LoRA or turn '{WorkflowParamKeys.MagicPrompt}' off.");
        g[Ideogram46Nodes.MagicPromptLora] = new LoraLoader
        {
            Model = baseModel,
            Clip = baseClip,
            LoraName = lora,
            StrengthModel = MagicPromptLoraModelStrength,
            StrengthClip = MagicPromptLoraClipStrength,
        };
        g[Ideogram46Nodes.MagicPrompt] = magicPrompt(LoraLoader.ClipOut(Ideogram46Nodes.MagicPromptLora));
        g[Ideogram46Nodes.Positive] = new CLIPTextEncodeWired { Text = new Output<Slot.String>(Ideogram46Nodes.MagicPrompt, 0), Clip = encoderClip };
        return CLIPTextEncodeWired.Out(Ideogram46Nodes.Positive);
    }

    /// <summary>Guidance-free sampling over <paramref name="sigmas"/> from <paramref name="latent"/>, then decode.</summary>
    public static Output<Slot.Image> SampleAndDecode(
        ComfyWorkflowGraph g,
        IIdeogram46Params p,
        Output<Slot.Model> model,
        Output<Slot.Vae> vae,
        Output<Slot.Conditioning> positive,
        Output<Slot.Latent> latent,
        Output<Slot.Sigmas> sigmas)
    {
        g[Ideogram46Nodes.Guider] = new BasicGuider { Model = model, Conditioning = positive };
        g[Ideogram46Nodes.SamplerSelect] = new KSamplerSelect { SamplerName = ComfyGraph.MapSampler(p.Sampler) };
        g[Ideogram46Nodes.Noise] = new RandomNoise { NoiseSeed = ComfyGraph.Seed(p.Seed) };
        g[Ideogram46Nodes.Sampler] = new SamplerCustomAdvanced
        {
            Noise = RandomNoise.Out(Ideogram46Nodes.Noise),
            Guider = BasicGuider.Out(Ideogram46Nodes.Guider),
            Sampler = KSamplerSelect.Out(Ideogram46Nodes.SamplerSelect),
            Sigmas = sigmas,
            LatentImage = latent,
        };
        g[Ideogram46Nodes.Decode] = new VAEDecode { Samples = SamplerCustomAdvanced.Out(Ideogram46Nodes.Sampler), Vae = vae };
        return VAEDecode.Out(Ideogram46Nodes.Decode);
    }
}
