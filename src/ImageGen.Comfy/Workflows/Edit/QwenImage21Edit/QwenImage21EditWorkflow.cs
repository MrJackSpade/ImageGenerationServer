namespace ImageGen.Comfy.Edit.QwenImage21Edit;

/// <summary>Qwen-Image 2.1 editing on the base checkpoint: a named scheduler over the configured steps.</summary>
public sealed class QwenImage21EditWorkflow : QwenImage21EditBase<MageFlowEditParams>
{
    public override string Name => "qwen-image-2-1-edit";

    protected override int ReferenceMax(MageFlowEditParams p) => p.ReferenceMax ?? 0;

    protected override QwenImage21Sampling Sampling(MageFlowEditParams p)
    {
        return new QwenImage21SchedulerSampling
        {
            Steps = p.Steps,
            Cfg = p.Cfg,
            Sampler = p.Sampler,
            Scheduler = p.Scheduler,
            Seed = p.Seed,
        };
    }
}
