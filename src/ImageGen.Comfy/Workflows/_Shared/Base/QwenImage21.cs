using ImageGen.Application.Rendering;

namespace ImageGen.Comfy;

/// <summary>Shared graph primitives for the unified Qwen-Image 2.1 generation and editing workflows.</summary>
internal static class QwenImage21Graph
{
    public static (Output<Slot.Model> Model, Output<Slot.Clip> Clip, Output<Slot.Vae> Vae) Load(
        ComfyWorkflowGraph g, ResolvedRequirements req)
    {
        g[QwenImage21Nodes.Model] = ComfyGraph.DiffusionLoaderNode(req.RequiredCheckpoint());
        g[QwenImage21Nodes.Clip] = new CLIPLoader
        {
            ClipName = req.TextEncoder(0),
            Type = ComfyWidgets.ClipType.QwenImage,
            Device = ComfyWidgets.Device.Default,
        };
        g[QwenImage21Nodes.Vae] = new VAELoader { VaeName = req.RequiredVae() };
        g[QwenImage21Nodes.Cache] = new QwenImage21Cache
        {
            Model = UNETLoader.ModelOut(QwenImage21Nodes.Model),
            Device = ComfyWidgets.QwenImageCache.Auto,
            Dtype = ComfyWidgets.QwenImageCache.Default,
        };
        return (QwenImage21Cache.Out(QwenImage21Nodes.Cache), CLIPLoader.ClipOut(QwenImage21Nodes.Clip), VAELoader.VaeOut(QwenImage21Nodes.Vae));
    }

    public static void SampleAndSave(ComfyWorkflowGraph g, QwenImage21Sampling sampling, Output<Slot.Model> model,
        Output<Slot.Vae> vae, Output<Slot.Conditioning> positive, Output<Slot.Conditioning> negative,
        Output<Slot.Latent> latent) =>
        Save(g, SampleAndDecode(g, sampling, model, vae, positive, negative, latent));

    /// <summary>Sample and decode, returning the decoded image so a caller can post-process it before saving.</summary>
    public static Output<Slot.Image> SampleAndDecode(ComfyWorkflowGraph g, QwenImage21Sampling sampling,
        Output<Slot.Model> model, Output<Slot.Vae> vae, Output<Slot.Conditioning> positive,
        Output<Slot.Conditioning> negative, Output<Slot.Latent> latent)
    {
        Output<Slot.Latent> denoised = sampling.Emit(g, model, positive, negative, latent);
        g[QwenImage21Nodes.Decode] = new VAEDecode { Samples = denoised, Vae = vae };
        return VAEDecode.Out(QwenImage21Nodes.Decode);
    }

    /// <summary>Save the finished image under the shared Qwen-Image 2.1 output prefix.</summary>
    public static void Save(ComfyWorkflowGraph g, Output<Slot.Image> image) =>
        g[QwenImage21Nodes.Save] = new SaveImage { Images = image, FilenamePrefix = OutputPrefixes.Generate };
}

/// <summary>The edit-only input keys on <c>TextEncodeQwenImage21</c>; references continue the <c>images.</c> autogrow group.</summary>
internal static class QwenImage21Inputs
{
    public const string Vae = "vae";
    public const string Image1 = "images.image_1";
}

internal static class QwenImage21Nodes
{
    public const string Model = "4";
    public const string Clip = "5";
    public const string Vae = "6";
    public const string Encode = "7";
    public const string Latent = "8";
    public const string Sampler = "9";
    public const string Decode = "11";
    public const string Save = "12";
    public const string Cache = "13";
    public const string Sigmas = "14";
    public const string SamplerSelect = "15";
    public const string Noise = "16";
    public const string Guider = "17";
    public const string Source = "20";
    public const string ExactPad = "30";
    public const string ExactCrop = "31";
    public const string CkAttention = "37";
}
