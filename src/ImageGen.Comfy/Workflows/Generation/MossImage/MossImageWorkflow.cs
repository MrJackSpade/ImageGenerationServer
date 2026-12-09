using ImageGen.Application.Rendering;
using System.Globalization;

namespace ImageGen.Comfy.Generation.MossImage;

/// <summary>
/// MOSS-Image text-to-image (OpenMOSS, ~5B single-stream DiT; Qwen3.5 9B text encoder; FLUX.2 small VAE). The plain
/// txt2img topology — UNETLoader + CLIPLoader type "moss_image" + EmptyFlux2LatentImage + KSampler — with one addition
/// from the official ComfyUI template: skip-layer guidance on the negative branch, spliced in at the base's reserved
/// denoise-model patch. The SFT and Base checkpoints both bind this workflow.
/// </summary>
public sealed class MossImageWorkflow : Txt2ImgWorkflow<MossImageParams>
{
    public override string Name => "moss-image";

    public override IReadOnlyList<ParamSpec> Schema => _schema;

    private static readonly IReadOnlyList<ParamSpec> _schema =
    [
        .. Txt2ImgWorkflowBase.SharedSchema,
        new() { Key = WorkflowParamKeys.SlgLayers, Type = ParamType.String, Label = "SLG layers" },
        new() { Key = WorkflowParamKeys.SlgStart, Type = ParamType.Double, Min = 0.0, Max = 1.0, Step = 0.01, Label = "SLG start" },
        new() { Key = WorkflowParamKeys.SlgEnd, Type = ParamType.Double, Min = 0.0, Max = 1.0, Step = 0.01, Label = "SLG end" },
    ];

    /// <summary>Splice skip-layer guidance in at the base's reserved node id "35". MOSS-Image is a single-stream DiT, so
    /// only single-stream blocks are listed; an empty double-stream list skips none.</summary>
    protected override Output<Slot.Model> PatchDenoiseModel(ComfyWorkflowGraph g, Output<Slot.Model> model,
        Output<Slot.Vae> vae, MossImageParams p)
    {
        if (p.SlgStart >= p.SlgEnd)
        {
            throw new RenderValidationException(
                $"'{WorkflowParamKeys.SlgStart}' ({p.SlgStart}) must be below '{WorkflowParamKeys.SlgEnd}' ({p.SlgEnd}).");
        }

        g[Nodes.DenoisePatch] = new SkipLayerGuidanceDiTSimple
        {
            Model = model,
            DoubleLayers = ComfyWidgets.LayerList.None,
            SingleLayers = LayerList(p.SlgLayers),
            StartPercent = p.SlgStart,
            EndPercent = p.SlgEnd,
        };
        return SkipLayerGuidanceDiTSimple.Out(Nodes.DenoisePatch);
    }

    /// <summary>Validate the comma-separated block indices and return them in canonical form.</summary>
    private static string LayerList(string text)
    {
        string[] parts = text.Split(',');
        int[] layers = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            string item = parts[i].Trim();
            if (!int.TryParse(item, NumberStyles.None, CultureInfo.InvariantCulture, out layers[i]))
            {
                throw new RenderValidationException(
                    $"'{WorkflowParamKeys.SlgLayers}' item {i + 1} must be a non-negative block index, but was '{item}'.");
            }
        }

        return string.Join(ComfyWidgets.LayerList.Separator, layers);
    }
}
