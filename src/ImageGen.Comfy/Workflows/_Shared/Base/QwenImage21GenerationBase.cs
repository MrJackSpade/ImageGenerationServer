using ImageGen.Application.Rendering;

namespace ImageGen.Comfy;

/// <summary>
/// Qwen-Image 2.1 text-to-image. Unlike the earlier 20B Qwen model it uses the unified <c>TextEncodeQwenImage21</c>
/// node, a standard empty latent, and the model's built-in flow schedule. The base and Turbo checkpoints share this
/// whole graph and differ only in how they sample, which each derived workflow supplies.
/// </summary>
public abstract class QwenImage21GenerationBase<TParams> : Txt2ImgWorkflow<TParams> where TParams : Txt2ImgParams
{
    /// <summary>The sampling this checkpoint uses, read from its configuration.</summary>
    protected abstract QwenImage21Sampling Sampling(TParams p);

    protected sealed override ComfyWorkflowGraph Build(TParams p, ResolvedRequirements req, WorkflowInputs inputs)
    {
        (int w, int h) = RenderSize(p, req, inputs);
        ComfyWorkflowGraph g = new();
        (Output<Slot.Model> model, Output<Slot.Clip> clip, Output<Slot.Vae> vae) = QwenImage21Graph.Load(g, req);
        (model, clip) = ApplyRuntimeModelInputs(g, model, clip, inputs, p.CkAttention, QwenImage21Nodes.CkAttention);

        g[QwenImage21Nodes.Encode] = new TextEncodeQwenImage21
        {
            Clip = clip,
            Prompt = inputs.Positive,
            NegativePrompt = inputs.Negative ?? "",
            Resolution = 1024,
        };
        g[QwenImage21Nodes.Latent] = new EmptyLatent(ComfyNodeTypes.EmptyLatentImage)
        {
            Width = w,
            Height = h,
            BatchSize = 1,
        };
        QwenImage21Graph.SampleAndSave(g, this.Sampling(p), model, vae,
            TextEncodeQwenImage21.PositiveOut(QwenImage21Nodes.Encode),
            TextEncodeQwenImage21.NegativeOut(QwenImage21Nodes.Encode),
            EmptyLatent.Out(QwenImage21Nodes.Latent));
        return g;
    }
}
