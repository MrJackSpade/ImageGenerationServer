namespace ImageGen.Comfy.Generation.QwenImage21Turbo;

/// <summary>
/// Qwen-Image 2.1 Turbo text-to-image: the same graph as the base checkpoint, sampled on the 8-step schedule saved with
/// the Turbo checkpoint (<c>ManualSigmas</c> → <c>SamplerCustomAdvanced</c>, CFG 1), as in Comfy-Org's Turbo template.
/// </summary>
public sealed class QwenImage21TurboWorkflow : QwenImage21GenerationBase<QwenImage21TurboParams>
{
    public override string Name => "qwen-image-2-1-turbo";

    public override IReadOnlyList<ParamSpec> Schema => _schema;

    private static readonly IReadOnlyList<ParamSpec> _schema =
    [
        .. Txt2ImgWorkflowBase.SharedSchema,
        new() { Key = WorkflowParamKeys.Sigmas, Type = ParamType.String, Label = "Sigmas" },
    ];

    protected override QwenImage21Sampling Sampling(QwenImage21TurboParams p) =>
        QwenImage21ManualSigmaSampling.Create(p.Steps, p.Sigmas, p.RequiredCfg(), p.Sampler, p.Seed);
}
