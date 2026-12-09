using ImageGen.Application.Rendering;

namespace ImageGen.Comfy;

/// <summary>
/// The Qwen-Image 2.1 Turbo checkpoint's sampling: the literal sigma schedule saved with the checkpoint, fed through
/// <see cref="ManualSigmas"/> → <see cref="SamplerCustomAdvanced"/> with a <see cref="CFGGuider"/>. Qwen documents that
/// the step count alone does not reproduce this schedule, so a named scheduler is never substituted for it.
/// </summary>
public sealed record QwenImage21ManualSigmaSampling : QwenImage21Sampling
{
    private QwenImage21ManualSigmaSampling(SigmaSchedule schedule, double cfg, string sampler, long seed)
    {
        Schedule = schedule;
        Cfg = cfg;
        Sampler = sampler;
        Seed = seed;
    }

    public SigmaSchedule Schedule { get; }

    public double Cfg { get; }

    public string Sampler { get; }

    public long Seed { get; }

    /// <summary>
    /// Parse the configuration's schedule and check it against the configuration's declared step count. The step count
    /// still drives the render-time estimate, so a schedule and a step count that disagree are refused rather than
    /// letting the estimate describe a different render from the one that runs.
    /// </summary>
    public static QwenImage21ManualSigmaSampling Create(int steps, string sigmas, double cfg, string sampler, long seed)
    {
        SigmaSchedule schedule = SigmaSchedule.Parse(sigmas, WorkflowParamKeys.Sigmas);
        if (schedule.Steps != steps)
        {
            throw new RenderValidationException(
                $"'{WorkflowParamKeys.Sigmas}' describes {schedule.Steps} steps but '{WorkflowParamKeys.Steps}' is {steps}. They must agree.");
        }

        return new QwenImage21ManualSigmaSampling(schedule, cfg, sampler, seed);
    }

    internal override Output<Slot.Latent> Emit(ComfyWorkflowGraph g, Output<Slot.Model> model,
        Output<Slot.Conditioning> positive, Output<Slot.Conditioning> negative, Output<Slot.Latent> latent)
    {
        g[QwenImage21Nodes.Sigmas] = new ManualSigmas { Sigmas = Schedule.ToWire() };
        g[QwenImage21Nodes.SamplerSelect] = new KSamplerSelect { SamplerName = ComfyGraph.MapSampler(Sampler) };
        g[QwenImage21Nodes.Noise] = new RandomNoise { NoiseSeed = ComfyGraph.Seed(Seed) };
        g[QwenImage21Nodes.Guider] = new CFGGuider { Model = model, Positive = positive, Negative = negative, Cfg = Cfg };
        g[QwenImage21Nodes.Sampler] = new SamplerCustomAdvanced
        {
            Noise = RandomNoise.Out(QwenImage21Nodes.Noise),
            Guider = CFGGuider.Out(QwenImage21Nodes.Guider),
            Sampler = KSamplerSelect.Out(QwenImage21Nodes.SamplerSelect),
            Sigmas = ManualSigmas.Out(QwenImage21Nodes.Sigmas),
            LatentImage = latent,
        };
        return SamplerCustomAdvanced.Out(QwenImage21Nodes.Sampler);
    }
}
