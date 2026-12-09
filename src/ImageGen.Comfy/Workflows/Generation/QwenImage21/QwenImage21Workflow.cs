namespace ImageGen.Comfy.Generation.QwenImage21;

/// <summary>Qwen-Image 2.1 text-to-image on the base checkpoint: a named scheduler over the configured steps.</summary>
public sealed class QwenImage21Workflow : QwenImage21GenerationBase<Txt2ImgParams>
{
    public override string Name => "qwen-image-2-1";

    protected override QwenImage21Sampling Sampling(Txt2ImgParams p)
    {
        return new QwenImage21SchedulerSampling
        {
            Steps = p.Steps,
            Cfg = p.RequiredCfg(),
            Sampler = p.Sampler,
            Scheduler = p.Scheduler,
            Seed = p.Seed,
        };
    }
}
