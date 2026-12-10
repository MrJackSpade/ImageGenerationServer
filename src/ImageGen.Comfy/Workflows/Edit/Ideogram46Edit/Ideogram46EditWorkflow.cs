using ImageGen.Application.Rendering;
using ImageGen.Domain.CodeAnalysis;

namespace ImageGen.Comfy.Edit.Ideogram46Edit;

/// <summary>
/// Ideogram 4.6 instruction editing — the official Comfy-Org <c>image_ideogram_4_6_image_edit</c> template on this
/// app's edit-resolution contract. The picture being edited and any attached references are VAE-encoded as reference
/// latents by <c>ReferenceMultiLatent</c> (the picture being edited first); its zeroed first latent is the canvas, so
/// the output is the working source's size. Sampling is the 4.6 guidance-free path shared with generation. With the
/// magic prompt on, Qwen3-VL with the magic-prompt LoRA reads the same pictures, in the same order, and writes the
/// edit-instruction caption that is encoded. <c>Ideogram46Snapback</c> then restores every pixel the edit did not
/// visibly change from the working source.
///
/// <para>Ideogram's reference pipeline works on a 32-px grid (one reference token is a 32×32-px tile), so the working
/// source is the source scaled to the megapixel budget on that grid — or, under exact-source, the upload padded onto
/// it and cropped back after snapback. Each reference is scaled to the same budget. The model accepts at most
/// <see cref="MaxReferenceTokens"/> reference tokens across all pictures; a request beyond that is refused.</para>
/// </summary>
public sealed class Ideogram46EditWorkflow : EditWorkflow<Ideogram46EditParams>
{
    /// <summary>The model's reference grid: 8× VAE downsampling × 4×4 latent patches per reference token.</summary>
    public const int Grid = 32;

    /// <summary>Ideogram 4.6's reference-token budget across every reference of one prompt (including the picture
    /// being edited), from its pipeline config's <c>max_reference_tokens</c>.</summary>
    public const int MaxReferenceTokens = 20480;

    /// <summary>The working-budget bounds: above the model's 256-px minimum side, up to its 4096×4096-pixel maximum.</summary>
    public const double MinMegapixels = 0.07;
    public const double MaxMegapixels = 16.0;

    /// <summary>The node-id ranges reserved for references (load at 70+i, scale at 80+i) hold ten; nine leaves room.</summary>
    public const int MaxExtraReferences = 9;

    public override string Name => "ideogram46-edit";
    public override bool NormalizesSourceResolution => true;
    public override bool SupportsEditQuality => true;

    [AllowNullable("the exact-source grid step; null on the base means the workflow has no exact-source path")]
    public override int? ExactSourceStep => Grid;

    public override IReadOnlyList<ParamSpec> Schema => _schema;

    private static readonly IReadOnlyList<ParamSpec> _schema =
    [
        .. EditWorkflowBase.SharedSchema,
        .. Ideogram46Graph.ScheduleSchema,
        .. Ideogram46Graph.MagicPromptSchema,
        new() { Key = WorkflowParamKeys.Megapixels, Type = ParamType.Double, Min = MinMegapixels, Max = MaxMegapixels, Step = 0.01, Label = "Edit resolution (MP)" },
        new() { Key = WorkflowParamKeys.Snapback, Type = ParamType.Bool, Label = "Snapback",
                Help = "Restore every pixel the edit did not visibly change from the source." },
        new() { Key = WorkflowParamKeys.SnapbackThreshold, Type = ParamType.Double, Min = 0, Max = 255, Step = 0.5, Label = "Snapback change threshold" },
        new() { Key = WorkflowParamKeys.SnapbackBlur, Type = ParamType.Double, Min = 0, Max = 64, Step = 0.5, Label = "Snapback blur" },
        new() { Key = WorkflowParamKeys.SnapbackFeather, Type = ParamType.Double, Min = 0, Max = 512, Step = 1, Label = "Snapback feather (px)" },
        new() { Key = WorkflowParamKeys.SnapbackShadeMatch, Type = ParamType.Bool, Label = "Snapback shade match" },
    ];

    protected override (double Megapixels, int ResolutionSteps)? EtaBudget(Ideogram46EditParams p) => (p.Megapixels, Grid);

    protected override (int Width, int Height) EtaRenderSize(Ideogram46EditParams p, ResolvedRequirements req,
        int sourceWidth, int sourceHeight, double? editMegapixels) =>
        BudgetScale.Snap(sourceWidth, sourceHeight, editMegapixels ?? p.Megapixels, Grid);

    protected override ComfyWorkflowGraph Build(Ideogram46EditParams p, ResolvedRequirements req, WorkflowInputs inputs)
    {
        string source = inputs.SourceImageName
            ?? throw new RenderValidationException("Ideogram 4.6 editing needs a source image, but none was provided.");
        IReadOnlyList<string> references = inputs.ImageReferences;
        if (references.Count > p.ReferenceMax)
        {
            throw new RenderValidationException($"This configuration accepts at most {p.ReferenceMax} reference image(s) besides the source; got {references.Count}.");
        }

        double mp = inputs.EditMegapixels ?? p.Megapixels;
        (int Width, int Height) sourceSize = (inputs.SourceWidth, inputs.SourceHeight);
        (int Width, int Height) paddedSize = (inputs.TargetWidth, inputs.TargetHeight);
        (int Width, int Height) working = inputs.ExactSourceResolution
            ? paddedSize
            : BudgetScale.Snap(sourceSize.Width, sourceSize.Height, mp, Grid);
        RefuseOverReferenceBudget(working, references.Count, mp);

        ComfyWorkflowGraph g = new();
        (Output<Slot.Model> model, Output<Slot.Clip> clip, Output<Slot.Vae> vae) = Ideogram46Graph.Load(g, req);

        g[Nodes.Source] = new LoadImage { Image = source };
        Output<Slot.Image> workingSource;
        if (inputs.ExactSourceResolution)
        {
            workingSource = ExactSourceCanvas.Pad(g, Nodes.ExactPad, LoadImage.ImageOut(Nodes.Source), sourceSize, paddedSize);
        }
        else
        {
            g[Nodes.WorkingSource] = new ImageScaleToTotalPixels
            {
                Image = LoadImage.ImageOut(Nodes.Source),
                UpscaleMethod = ComfyWidgets.Upscale.Lanczos,
                Megapixels = mp,
                ResolutionSteps = Grid,
            };
            workingSource = ImageScaleToTotalPixels.Out(Nodes.WorkingSource);
        }

        List<Output<Slot.Image>> pictures = new(references.Count + 1) { workingSource };
        for (int i = 0; i < references.Count; i++)
        {
            string load = (ReferenceNodeIds.LoadBase + i).ToString(), scale = (ReferenceNodeIds.ScaleBase + i).ToString();
            g[load] = new LoadImage { Image = references[i] };
            g[scale] = new ImageScaleToTotalPixels { Image = LoadImage.ImageOut(load), UpscaleMethod = ComfyWidgets.Upscale.Lanczos, Megapixels = mp, ResolutionSteps = Grid };
            pictures.Add(ImageScaleToTotalPixels.Out(scale));
        }

        Output<Slot.Conditioning> encoded = Ideogram46Graph.Encode(g, p, model, clip, clip, inputs.Positive,
            loraClip => new Ideogram46EditMagicPrompt
            {
                Clip = loraClip,
                Prompt = inputs.Positive,
                Seed = ComfyGraph.Seed(p.Seed),
                MaxLength = p.MagicPromptMaxLength,
                Temperature = p.MagicPromptTemperature,
                TopK = p.MagicPromptTopK,
                TopP = p.MagicPromptTopP,
                ImageInputs = Ideogram46EditMagicPrompt.Images(pictures),
            });

        g[Nodes.References] = new ReferenceMultiLatent
        {
            Positive = encoded,
            Vae = vae,
            Resolution = ComfyWidgets.ReferenceResolution.Keep,  // every picture is already on the grid
            ImageInputs = ReferenceMultiLatent.Images(pictures),
        };
        g[Nodes.WorkingSize] = new GetImageSize { Image = workingSource };
        g[Ideogram46Nodes.Sigmas] = new Ideogram4SchedulerFromSize
        {
            Steps = p.Steps,
            Width = GetImageSize.WidthOut(Nodes.WorkingSize),
            Height = GetImageSize.HeightOut(Nodes.WorkingSize),
            Mu = p.Mu,
            Std = p.Std,
            Alpha = p.Alpha,
        };
        Output<Slot.Image> decoded = Ideogram46Graph.SampleAndDecode(g, p, model, vae,
            ReferenceMultiLatent.PositiveOut(Nodes.References),
            ReferenceMultiLatent.CanvasOut(Nodes.References),
            Ideogram4SchedulerFromSize.Out(Ideogram46Nodes.Sigmas));

        Output<Slot.Image> edited = decoded;
        if (p.Snapback)
        {
            g[Nodes.Snapback] = new Ideogram46Snapback
            {
                Image = decoded,
                Reference = workingSource,
                ChangeThreshold = p.SnapbackThreshold,
                Blur = p.SnapbackBlur,
                Feather = p.SnapbackFeather,
                ShadeMatch = p.SnapbackShadeMatch,
            };
            edited = Ideogram46Snapback.Out(Nodes.Snapback);
        }

        Output<Slot.Image> output = inputs.ExactSourceResolution
            ? ExactSourceCanvas.Crop(g, Nodes.ExactCrop, edited, sourceSize, paddedSize)
            : edited;
        g[Ideogram46Nodes.Save] = new SaveImage { Images = output, FilenamePrefix = OutputPrefixes.Edit };
        return g;
    }

    /// <summary>Refuse a request whose pictures exceed the model's reference-token budget. The working source's size is
    /// exact; each reference is scaled to the same budget, so it is counted at that budget's area on the grid.</summary>
    private static void RefuseOverReferenceBudget((int Width, int Height) working, int referenceCount, double megapixels)
    {
        const int tile = Grid * Grid;
        long sourceTokens = (long)working.Width * working.Height / tile;
        long perReference = (long)Math.Round(megapixels * 1024 * 1024 / tile);
        long total = sourceTokens + (referenceCount * perReference);
        if (total > MaxReferenceTokens)
        {
            throw new RenderValidationException(
                $"Ideogram 4.6 accepts at most {MaxReferenceTokens} reference tokens (32×32-px tiles) across the source and its references; "
                + $"this request needs about {total}. Use fewer references or a lower edit resolution.");
        }
    }
}

/// <summary>The edit graph's own node ids; the loader head and sampler use <see cref="Ideogram46Nodes"/>.</summary>
file static class Nodes
{
    public const string Source = "55";
    public const string WorkingSource = "56";
    public const string ExactPad = "57";
    public const string References = "59";
    public const string WorkingSize = "60";
    public const string Snapback = "61";
    public const string ExactCrop = "62";
}

/// <summary>Where each attached reference's nodes start: reference <c>i</c> loads at <c>LoadBase + i</c> and is
/// scaled at <c>ScaleBase + i</c>.</summary>
file static class ReferenceNodeIds
{
    public const int LoadBase = 70;
    public const int ScaleBase = 80;
}
