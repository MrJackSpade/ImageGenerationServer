namespace ImageGen.Comfy.Generation.Ideogram46;

/// <summary>
/// Ideogram 4.6 text-to-image — the official Comfy-Org <c>image_ideogram_4_6_text_to_image</c> template. One diffusion
/// model and no classifier-free guidance (<c>BasicGuider</c>), 12 steps on <c>Ideogram4Scheduler</c> with the 4.6
/// profile (mu 1.25, std 2.25, alpha 0.25), Flux.2 latent and VAE, Qwen3-VL 8B encoder (CLIPLoader type "ideogram4").
/// By default the prompt first goes through <c>Ideogram46MagicPrompt</c> — Qwen3-VL with the magic-prompt LoRA, framed
/// by the output aspect ratio — which writes the structured JSON caption the model was trained on; that caption is
/// encoded by the encoder without the LoRA. With the magic prompt off the prompt is encoded as written.
/// </summary>
public sealed class Ideogram46Workflow : Txt2ImgWorkflow<Ideogram46Params>
{
    public override string Name => "ideogram46";

    public override IReadOnlyList<ParamSpec> Schema => _schema;

    private static readonly IReadOnlyList<ParamSpec> _schema =
    [
        .. Txt2ImgWorkflowBase.SharedSchema,
        .. Ideogram46Graph.ScheduleSchema,
        .. Ideogram46Graph.MagicPromptSchema,
    ];

    protected override ComfyWorkflowGraph Build(Ideogram46Params p, ResolvedRequirements req, WorkflowInputs inputs)
    {
        (int w, int h) = RenderSize(p, req, inputs);
        ComfyWorkflowGraph g = new();

        (Output<Slot.Model> baseModel, Output<Slot.Clip> baseClip, Output<Slot.Vae> vae) = Ideogram46Graph.Load(g, req);
        (Output<Slot.Model> model, Output<Slot.Clip> encoderClip) = ApplyRuntimeModelInputs(g, baseModel, baseClip, inputs, p.CkAttention);

        Output<Slot.Conditioning> positive = Ideogram46Graph.Encode(g, p, baseModel, baseClip, encoderClip, inputs.Positive,
            loraClip => new Ideogram46MagicPrompt
            {
                Clip = loraClip,
                Prompt = inputs.Positive,
                Width = w,
                Height = h,
                Seed = ComfyGraph.Seed(p.Seed),
                MaxLength = p.MagicPromptMaxLength,
                Temperature = p.MagicPromptTemperature,
                TopK = p.MagicPromptTopK,
                TopP = p.MagicPromptTopP,
            });

        g[Ideogram46Nodes.Latent] = new EmptyLatent(ComfyNodeTypes.EmptyFlux2LatentImage) { Width = w, Height = h, BatchSize = 1 };
        g[Ideogram46Nodes.Sigmas] = new Ideogram4Scheduler { Steps = p.Steps, Width = w, Height = h, Mu = p.Mu, Std = p.Std, Alpha = p.Alpha };
        Output<Slot.Image> decoded = Ideogram46Graph.SampleAndDecode(g, p, model, vae, positive,
            EmptyLatent.Out(Ideogram46Nodes.Latent), Ideogram4Scheduler.Out(Ideogram46Nodes.Sigmas));
        g[Ideogram46Nodes.Save] = new SaveImage { Images = decoded, FilenamePrefix = OutputPrefixes.Generate };
        return g;
    }
}
