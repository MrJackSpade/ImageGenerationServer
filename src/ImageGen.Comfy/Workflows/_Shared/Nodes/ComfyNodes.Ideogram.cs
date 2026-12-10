using System.Text.Json.Serialization;

namespace ImageGen.Comfy;

/// <summary>Ideogram's logit-normal sigma schedule (ComfyUI core <c>Ideogram4Scheduler</c>), driven through
/// <see cref="SamplerCustomAdvanced"/>. Ideogram 4 and 4.6 share the node and differ only in its profile: <c>mu</c>,
/// <c>std</c> and the resolution shift <c>alpha</c> (mean = mu + alpha * ln(pixels / 512²)). Literal dimensions — the
/// generation graphs know their render size up front.</summary>
public sealed record Ideogram4Scheduler : ComfyNode
{
    internal override string ClassType => ComfyNodeTypes.Ideogram4Scheduler;
    [JsonPropertyName("steps")] public required int Steps { get; init; }
    [JsonPropertyName("width")] public required int Width { get; init; }
    [JsonPropertyName("height")] public required int Height { get; init; }
    [JsonPropertyName("mu")] public required double Mu { get; init; }
    [JsonPropertyName("std")] public required double Std { get; init; }
    [JsonPropertyName("alpha")] public required double Alpha { get; init; }
    public static Output<Slot.Sigmas> Out(string id) => new(id, 0);
}

/// <summary>The same scheduler with its dimensions WIRED from <see cref="GetImageSize"/> on the normalized edit source,
/// so the resolution term follows the image the VAE actually encodes rather than a number computed beside it.</summary>
public sealed record Ideogram4SchedulerFromSize : ComfyNode
{
    internal override string ClassType => ComfyNodeTypes.Ideogram4Scheduler;
    [JsonPropertyName("steps")] public required int Steps { get; init; }
    [JsonPropertyName("width")] public required Output<Slot.Int> Width { get; init; }
    [JsonPropertyName("height")] public required Output<Slot.Int> Height { get; init; }
    [JsonPropertyName("mu")] public required double Mu { get; init; }
    [JsonPropertyName("std")] public required double Std { get; init; }
    [JsonPropertyName("alpha")] public required double Alpha { get; init; }
    public static Output<Slot.Sigmas> Out(string id) => new(id, 0);
}

/// <summary><c>CLIPTextEncode</c> whose text is WIRED from another node's STRING output (the Ideogram 4.6 magic
/// prompt's caption) instead of a literal. A distinct record because the input is an edge here and a value on
/// <see cref="CLIPTextEncode"/>.</summary>
public sealed record CLIPTextEncodeWired : ComfyNode
{
    internal override string ClassType => ComfyNodeTypes.CLIPTextEncode;
    [JsonPropertyName("text")] public required Output<Slot.String> Text { get; init; }
    [JsonPropertyName("clip")] public required Output<Slot.Clip> Clip { get; init; }
    public static Output<Slot.Conditioning> Out(string id) => new(id, 0);
}

/// <summary>Ideogram 4.6's magic prompt for TEXT→image (ComfyUI core, v0.48+): Qwen3-VL with the magic-prompt LoRA
/// expands the user prompt into the structured JSON caption the DiT was trained on. Two LLM passes (brief, then
/// caption), framed by the output aspect ratio taken from <c>width</c>/<c>height</c>. Output 0 is the caption STRING;
/// it is encoded by the text encoder WITHOUT the LoRA.</summary>
public sealed record Ideogram46MagicPrompt : ComfyNode
{
    internal override string ClassType => ComfyNodeTypes.Ideogram46MagicPrompt;
    [JsonPropertyName("clip")] public required Output<Slot.Clip> Clip { get; init; }
    [JsonPropertyName("prompt")] public required string Prompt { get; init; }
    [JsonPropertyName("width")] public required int Width { get; init; }
    [JsonPropertyName("height")] public required int Height { get; init; }
    [JsonPropertyName("seed")] public required long Seed { get; init; }
    [JsonPropertyName("max_length")] public required int MaxLength { get; init; }
    [JsonPropertyName("temperature")] public required double Temperature { get; init; }
    [JsonPropertyName("top_k")] public required int TopK { get; init; }
    [JsonPropertyName("top_p")] public required double TopP { get; init; }
    public static Output<Slot.String> Out(string id) => new(id, 0);
}

/// <summary>The same magic-prompt node in EDIT mode: with images attached it writes an edit-instruction caption from
/// the user's request and the pictures themselves, and ignores width/height, so they are not sent. The images are the
/// node's autogrow group, 1-based (<c>images.image1</c> is the picture being edited), built only by
/// <see cref="Images"/>; they must be the same pictures, in the same order, as <see cref="ReferenceMultiLatent"/>.</summary>
public sealed record Ideogram46EditMagicPrompt : ComfyNode
{
    internal override string ClassType => ComfyNodeTypes.Ideogram46MagicPrompt;
    [JsonPropertyName("clip")] public required Output<Slot.Clip> Clip { get; init; }
    [JsonPropertyName("prompt")] public required string Prompt { get; init; }
    [JsonPropertyName("seed")] public required long Seed { get; init; }
    [JsonPropertyName("max_length")] public required int MaxLength { get; init; }
    [JsonPropertyName("temperature")] public required double Temperature { get; init; }
    [JsonPropertyName("top_k")] public required int TopK { get; init; }
    [JsonPropertyName("top_p")] public required double TopP { get; init; }

    /// <summary>The flattened <c>images.image{n}</c> autogrow map; populate it with <see cref="Images"/>.</summary>
    [JsonExtensionData] public Dictionary<string, object> ImageInputs { get; init; } = [];

    /// <summary>Index 0 (the picture being edited) becomes <c>images.image1</c>, and so on.</summary>
    public static Dictionary<string, object> Images(IReadOnlyList<Output<Slot.Image>> images) =>
        AutogrowImages.Map(images, firstIndex: 1);

    public static Output<Slot.String> Out(string id) => new(id, 0);
}

/// <summary>Encodes reference images through the VAE and appends their latents to the conditioning
/// (ComfyUI core <c>ReferenceMultiLatent</c>, "Set Reference Multi Latent"). Its third output is the first reference's
/// latent multiplied by zero — the edit canvas, exactly the size of the picture being edited. <c>resolution</c> is a
/// dynamic combo; "keep resolution" encodes each image at the size it arrives. The images are the node's autogrow
/// group, 0-based (<c>images.image0</c> is the picture being edited), built only by <see cref="Images"/>. With no VAE
/// connected the node silently drops every reference, so the VAE is required here.</summary>
public sealed record ReferenceMultiLatent : ComfyNode
{
    internal override string ClassType => ComfyNodeTypes.ReferenceMultiLatent;
    [JsonPropertyName("positive")] public required Output<Slot.Conditioning> Positive { get; init; }
    [JsonPropertyName("vae")] public required Output<Slot.Vae> Vae { get; init; }
    [JsonPropertyName("resolution")] public required string Resolution { get; init; }

    /// <summary>The flattened <c>images.image{n}</c> autogrow map; populate it with <see cref="Images"/>.</summary>
    [JsonExtensionData] public Dictionary<string, object> ImageInputs { get; init; } = [];

    /// <summary>Index 0 (the picture being edited) becomes <c>images.image0</c>, and so on.</summary>
    public static Dictionary<string, object> Images(IReadOnlyList<Output<Slot.Image>> images) =>
        AutogrowImages.Map(images, firstIndex: 0);

    public static Output<Slot.Conditioning> PositiveOut(string id) => new(id, 0);
    public static Output<Slot.Latent> CanvasOut(string id) => new(id, 2);
}

/// <summary>Ideogram 4.6's edit snapback (ComfyUI core): restores from <c>reference</c> every pixel the edit did not
/// visibly change, feathering into the changed regions and matching shade at their border, so unedited areas stay
/// exact across repeated edits. It applies only when the decode is the reference's size (or that size floored to the
/// 32-px grid); any other size passes through unchanged.</summary>
public sealed record Ideogram46Snapback : ComfyNode
{
    internal override string ClassType => ComfyNodeTypes.Ideogram46Snapback;
    [JsonPropertyName("image")] public required Output<Slot.Image> Image { get; init; }
    [JsonPropertyName("reference")] public required Output<Slot.Image> Reference { get; init; }
    [JsonPropertyName("change_threshold")] public required double ChangeThreshold { get; init; }
    [JsonPropertyName("blur")] public required double Blur { get; init; }
    [JsonPropertyName("feather")] public required double Feather { get; init; }
    [JsonPropertyName("shade_match")] public required bool ShadeMatch { get; init; }
    public static Output<Slot.Image> Out(string id) => new(id, 0);
}

/// <summary>Owns the wire format of an <c>images.image{n}</c> autogrow group: ComfyUI receives each slot as a flat
/// dotted key and re-nests it server-side. The numbering base differs per node, so callers state it.</summary>
internal static class AutogrowImages
{
    public static Dictionary<string, object> Map(IReadOnlyList<Output<Slot.Image>> images, int firstIndex)
    {
        Dictionary<string, object> map = new(images.Count);
        for (int i = 0; i < images.Count; i++)
        {
            map[$"images.image{i + firstIndex}"] = new object[] { images[i].NodeId, images[i].Index };
        }

        return map;
    }
}
