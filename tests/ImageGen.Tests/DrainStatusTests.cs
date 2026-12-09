using ImageGen.Application.Rendering;
using ImageGen.Web.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace ImageGen.Tests;

/// <summary>The deploy drain probe is what stops a deploy from killing a render mid-flight, so it must actually answer.
/// It once threw on every request: a <c>(Task)</c> cast on the route lambda's result compiled and failed at runtime,
/// leaving every deploy blind to in-flight work.</summary>
public sealed class DrainStatusTests
{
    [Fact]
    public async Task Probe_writes_the_counts_under_the_names_the_deploy_script_reads()
    {
        DefaultHttpContext context = new() { RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider() };
        using MemoryStream body = new();
        context.Response.Body = body;

        await TypedResults.Ok(DrainStatus.From(new WorkloadSnapshot(ActiveJobs: 2, InFlightSlots: 1, ExecutingSlots: 1, WaitingSlots: 5)))
            .ExecuteAsync(context);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(body.ToArray());
        JsonElement root = doc.RootElement;
        Assert.Equal(2, root.GetProperty("activeJobs").GetInt32());
        Assert.Equal(1, root.GetProperty("inFlightSlots").GetInt32());
        Assert.Equal(1, root.GetProperty("runningSlots").GetInt32());
        Assert.Equal(1, root.GetProperty("executingSlots").GetInt32());
        Assert.Equal(5, root.GetProperty("queuedSlots").GetInt32());
    }

    [Fact]
    public void Legacy_running_slots_always_mirrors_in_flight_slots()
    {
        DrainStatus status = DrainStatus.From(new WorkloadSnapshot(ActiveJobs: 1, InFlightSlots: 1, ExecutingSlots: 0, WaitingSlots: 0));
        Assert.Equal(status.InFlightSlots, status.RunningSlots);
    }

    [Fact]
    public void Program_maps_the_probe_without_casting_its_result()
    {
        string program = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ImageGen.Web", "Program.cs"));
        Assert.Contains("TypedResults.Ok(DrainStatus.From(queue.Workload()))", program, StringComparison.Ordinal);
        Assert.DoesNotContain("(Task)Results", program, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ImageGen.slnx")))
        {
            dir = dir.Parent;
        }

        return Assert.IsType<DirectoryInfo>(dir).FullName;
    }
}
