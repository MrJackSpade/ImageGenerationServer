namespace ImageGen.Comfy;

/// <summary>The base Qwen-Image 2.1 checkpoint's sampling: one <see cref="KSampler"/> over a named scheduler.</summary>
public sealed record QwenImage21SchedulerSampling : QwenImage21Sampling
{
    public required int Steps { get; init; }

    public required double Cfg { get; init; }

    public required string Sampler { get; init; }

    public required string Scheduler { get; init; }

    public required long Seed { get; init; }

    internal override Output<Slot.Latent> Emit(ComfyWorkflowGraph g, Output<Slot.Model> model,
        Output<Slot.Conditioning> positive, Output<Slot.Conditioning> negative, Output<Slot.Latent> latent)
    {
        g[QwenImage21Nodes.Sampler] = new KSampler
        {
            Seed = ComfyGraph.Seed(Seed),
            Steps = Steps,
            Cfg = Cfg,
            SamplerName = ComfyGraph.MapSampler(Sampler),
            Scheduler = ComfyGraph.MapScheduler(Scheduler),
            Denoise = 1.0,
            Model = model,
            Positive = positive,
            Negative = negative,
            LatentImage = latent,
        };
        return KSampler.Out(QwenImage21Nodes.Sampler);
    }
}
