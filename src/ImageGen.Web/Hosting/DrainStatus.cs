using ImageGen.Application.Rendering;
using ImageGen.Domain;

namespace ImageGen.Web.Hosting;

/// <summary>
/// The anonymous ops/deploy drain probe's payload: how much render work is in flight, so a deploy can wait it out
/// before stopping the app. Slots merely waiting re-hydrate and resume, so the gate keys on work in flight, not queue
/// depth. Counts only — no prompts, no user data. Serialized camelCase by the minimal-API JSON defaults.
/// </summary>
/// <param name="ActiveJobs">Jobs with any non-terminal slot.</param>
/// <param name="InFlightSlots">What the drain waits out: the slot the worker holds, from pick to resolution. Broader
/// than "on the GPU" on purpose — stopping mid-prompt-build, or while the backend has the prompt queued, orphans it
/// just as badly.</param>
/// <param name="RunningSlots">The legacy name the deploy script keys on, kept identical to
/// <paramref name="InFlightSlots"/> and never dropped: a deploy runs the NEW script against the OLD app and vice-versa,
/// and a script reading a field this payload no longer had would read 0 and stop the app mid-render.</param>
/// <param name="ExecutingSlots">On the GPU right now — the narrow fact a user is shown as "running" (0 or 1).</param>
/// <param name="QueuedSlots">Slots still waiting to be picked.</param>
public sealed record DrainStatus(int ActiveJobs, int InFlightSlots, int RunningSlots, int ExecutingSlots, int QueuedSlots)
{
    /// <summary>Project one consistent workload snapshot onto the probe payload.</summary>
    public static DrainStatus From(WorkloadSnapshot workload)
    {
        _ = Ensure.NotNull(workload);
        return new DrainStatus(workload.ActiveJobs, workload.InFlightSlots, workload.InFlightSlots, workload.ExecutingSlots, workload.WaitingSlots);
    }
}
