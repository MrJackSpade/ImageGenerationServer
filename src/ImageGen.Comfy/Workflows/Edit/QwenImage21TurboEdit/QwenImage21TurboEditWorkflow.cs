namespace ImageGen.Comfy.Edit.QwenImage21TurboEdit;

/// <summary>
/// Qwen-Image 2.1 Turbo editing: the same graph as the base editor, sampled on the 8-step schedule saved with the
/// Turbo checkpoint (<c>ManualSigmas</c> → <c>SamplerCustomAdvanced</c>, CFG 1), as in Comfy-Org's Turbo edit template.
/// </summary>
public sealed class QwenImage21TurboEditWorkflow : QwenImage21EditBase<QwenImage21TurboEditParams>
{
    public override string Name => "qwen-image-2-1-turbo-edit";

    public override IReadOnlyList<ParamSpec> Schema => _schema;

    private static readonly IReadOnlyList<ParamSpec> _schema =
    [
        .. EditWorkflowBase.SharedSchema,
        new() { Key = WorkflowParamKeys.Sigmas, Type = ParamType.String, Label = "Sigmas" },
    ];

    protected override int ReferenceMax(QwenImage21TurboEditParams p) => p.ReferenceMax ?? 0;

    protected override QwenImage21Sampling Sampling(QwenImage21TurboEditParams p) =>
        QwenImage21ManualSigmaSampling.Create(p.Steps, p.Sigmas, p.Cfg, p.Sampler, p.Seed);
}
