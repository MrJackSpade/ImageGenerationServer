namespace ImageGen.Comfy;

/// <summary>
/// How a Qwen-Image 2.1 graph turns its conditioning and starting latent into a denoised latent. The base checkpoint
/// samples a named scheduler over N steps (<see cref="QwenImage21SchedulerSampling"/>); the Turbo checkpoint samples the
/// literal schedule it was distilled on (<see cref="QwenImage21ManualSigmaSampling"/>). Everything around the sampler —
/// loaders, prefix KV cache, encoder, decode, save — is identical, so the generation and edit graphs take the sampling
/// as a value rather than forking per checkpoint.
/// </summary>
public abstract record QwenImage21Sampling
{
    /// <summary>Emit the sampling nodes and return the denoised latent.</summary>
    internal abstract Output<Slot.Latent> Emit(ComfyWorkflowGraph g, Output<Slot.Model> model,
        Output<Slot.Conditioning> positive, Output<Slot.Conditioning> negative, Output<Slot.Latent> latent);
}
