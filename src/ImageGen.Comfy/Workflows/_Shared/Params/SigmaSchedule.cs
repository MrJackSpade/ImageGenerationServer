using ImageGen.Application.Rendering;
using System.Globalization;

namespace ImageGen.Comfy;

/// <summary>
/// A literal sigma schedule declared by a configuration — the exact noise levels a distilled checkpoint was trained to
/// sample on, ending at zero. Parsed once at the params boundary; a malformed schedule is a configuration error and is
/// refused, never repaired.
/// </summary>
public sealed class SigmaSchedule
{
    private SigmaSchedule(IReadOnlyList<double> values) => Values = values;

    /// <summary>The noise levels, strictly descending, last one zero.</summary>
    public IReadOnlyList<double> Values { get; }

    /// <summary>The denoising steps this schedule takes: one per interval between consecutive sigmas.</summary>
    public int Steps => Values.Count - 1;

    /// <summary>Parse the comma-separated schedule held by the <paramref name="key"/> parameter.</summary>
    public static SigmaSchedule Parse(string text, string key)
    {
        string[] parts = text.Split(',');
        if (parts.Length < 2)
        {
            throw new RenderValidationException(
                $"'{key}' must list at least two comma-separated sigmas (a start level and the final 0).");
        }

        double[] values = new double[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            string item = parts[i].Trim();
            if (!double.TryParse(item, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                || !double.IsFinite(value) || value < 0)
            {
                throw new RenderValidationException(
                    $"'{key}' item {i + 1} must be a finite, non-negative number, but was '{item}'.");
            }

            if (i > 0 && value >= values[i - 1])
            {
                throw new RenderValidationException(
                    $"'{key}' must be strictly descending, but item {i + 1} ({item}) is not below item {i} ({parts[i - 1].Trim()}).");
            }

            values[i] = value;
        }

        if (values[^1] != 0)
        {
            throw new RenderValidationException($"'{key}' must end at 0 so the sampler finishes fully denoised.");
        }

        return new SigmaSchedule(values);
    }

    /// <summary>The schedule as the comma-separated decimal string <c>ManualSigmas</c> reads.</summary>
    public string ToWire() =>
        string.Join(ComfyWidgets.SigmaList.Separator,
            Values.Select(v => v.ToString(ComfyWidgets.SigmaList.Format, CultureInfo.InvariantCulture)));
}
