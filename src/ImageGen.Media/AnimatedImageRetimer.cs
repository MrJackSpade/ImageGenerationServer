using ImageGen.Domain;
using ImageGen.Domain.CodeAnalysis;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace ImageGen.Media;

/// <summary>
/// Animated images (GIF, animated WebP, APNG) as timed clips. Their frames carry individual display durations, and a
/// consumer that reads frames at a fixed rate (MiniMax-H3 reads reference-video frames at 24 fps) would replay a
/// variable-delay GIF at the wrong speed if fed its raw frames. So the clip is resampled by timestamp: output frame
/// <c>k</c> shows whichever source frame is on screen at <c>k / fps</c> seconds — frames are repeated or skipped, never
/// blended, and the result runs for the source's real duration.
///
/// <para>The output is a lossless animated PNG of the composited frames (ImageSharp decodes each frame to the full
/// canvas with disposal applied), so the resample is the only change made to the pixels.</para>
/// </summary>
[AllowMagicStrings("exception messages")]
public static class AnimatedImageRetimer
{
    /// <summary>Milliseconds per GIF delay unit (GIF delays are in hundredths of a second).</summary>
    private const int GifDelayUnitMs = 10;

    /// <summary>Browsers play a GIF frame whose delay is 0 or 1 hundredths as 100 ms (Chromium and Firefox both apply
    /// this to GIFs); a GIF authored with such a delay is shown at this duration everywhere it is viewed, so it is the
    /// duration the clip actually has.</summary>
    private const int GifMinimumHonouredDelayHundredths = 2;

    /// <summary>The duration browsers give a GIF frame below <see cref="GifMinimumHonouredDelayHundredths"/>.</summary>
    private const int GifBrowserDefaultDelayMs = 100;

    /// <summary>True when the bytes are a timed multi-frame image — a GIF, WebP or PNG with more than one frame. A still
    /// image, or a multi-frame format without frame timing (e.g. a multi-page TIFF), is not.</summary>
    public static bool IsAnimated(byte[] bytes)
    {
        ImageInfo info = Image.Identify(bytes);
        IImageFormat? format = info.Metadata.DecodedImageFormat;
        bool timed = format is GifFormat or WebpFormat or PngFormat;
        return timed && info.FrameMetadataCollection.Count > 1;
    }

    /// <summary>Resample an animated image to <paramref name="framesPerSecond"/> by timestamp and encode it as a lossless
    /// animated PNG with that constant frame duration. Throws when the bytes are not an animated image or a frame's
    /// duration cannot be determined.</summary>
    public static byte[] ToConstantRateApng(byte[] animated, int framesPerSecond, CancellationToken ct)
    {
        _ = Ensure.GreaterThanZero(framesPerSecond);
        using Image<Rgba32> source = Image.Load<Rgba32>(animated);
        if (source.Frames.Count < 2)
        {
            throw new InvalidOperationException(
                $"Retiming needs an animated image; this one has {source.Frames.Count} frame(s).");
        }

        IImageFormat format = source.Metadata.DecodedImageFormat
            ?? throw new InvalidOperationException("The animated image's format could not be determined.");
        int[] delaysMs = new int[source.Frames.Count];
        for (int f = 0; f < delaysMs.Length; f++)
        {
            delaysMs[f] = FrameDelayMs(format, source.Frames[f]);
        }

        int[] picks = SourceFrameIndices(delaysMs, framesPerSecond);
        using Image<Rgba32> output = new(source.Width, source.Height);
        foreach (int pick in picks)
        {
            ct.ThrowIfCancellationRequested();
            ImageFrame<Rgba32> added = output.Frames.AddFrame(source.Frames[pick]);
            PngFrameMetadata meta = added.Metadata.GetPngMetadata();
            meta.FrameDelay = new Rational(1, (uint)framesPerSecond);
            meta.DisposalMethod = PngDisposalMethod.DoNotDispose;
            meta.BlendMethod = PngBlendMethod.Source;
        }

        // The blank root the constructor made goes only now: an image can never be left with zero frames.
        output.Frames.RemoveFrame(0);

        using MemoryStream ms = new();
        output.Save(ms, new PngEncoder());
        return ms.ToArray();
    }

    /// <summary>For a clip whose frame <c>i</c> is shown for <paramref name="delaysMs"/>[i] milliseconds, the source frame
    /// on screen at each output instant <c>k / fps</c>. The output covers the whole clip: its length is
    /// <c>ceil(total × fps / 1000)</c>, so even a frame shorter than one output interval is never lost at the end. Pure
    /// integer arithmetic, so an instant exactly on a frame boundary always lands on the later frame.</summary>
    public static int[] SourceFrameIndices(IReadOnlyList<int> delaysMs, int framesPerSecond)
    {
        _ = Ensure.NotEmpty(delaysMs);
        _ = Ensure.GreaterThanZero(framesPerSecond);
        long totalMs = 0;
        foreach (int d in delaysMs)
        {
            totalMs += Ensure.GreaterThanZero(d, nameof(delaysMs));
        }

        long count = ((totalMs * framesPerSecond) + 999) / 1000;
        int[] picks = new int[count];
        int src = 0;
        long srcEndMs = delaysMs[0];
        for (long k = 0; k < count; k++)
        {
            // Output instant k/fps seconds is at or past the current frame's end ⇔ k·1000 ≥ end·fps.
            while (k * 1000 >= srcEndMs * framesPerSecond)
            {
                src++;
                srcEndMs += delaysMs[src];
            }

            picks[k] = src;
        }

        return picks;
    }

    /// <summary>A GIF delay in hundredths of a second as the milliseconds it is displayed for (see
    /// <see cref="GifMinimumHonouredDelayHundredths"/>).</summary>
    public static int GifDelayMs(int hundredths) =>
        hundredths < GifMinimumHonouredDelayHundredths ? GifBrowserDefaultDelayMs : hundredths * GifDelayUnitMs;

    /// <summary>One frame's display duration in milliseconds, read from the format's own frame metadata. WebP and APNG
    /// carry exact durations; a non-positive one has no defined playback time, so it is refused rather than guessed.</summary>
    private static int FrameDelayMs(IImageFormat format, ImageFrame<Rgba32> frame)
    {
        switch (format)
        {
            case GifFormat:
                return GifDelayMs(frame.Metadata.GetGifMetadata().FrameDelay);
            case WebpFormat:
                uint webpMs = frame.Metadata.GetWebpMetadata().FrameDelay;
                return webpMs > 0
                    ? checked((int)webpMs)
                    : throw new InvalidOperationException("An animated WebP frame has a zero duration; its playback time is undefined.");
            case PngFormat:
                Rational pngDelay = frame.Metadata.GetPngMetadata().FrameDelay;
                if (pngDelay.Numerator == 0)
                {
                    throw new InvalidOperationException("An animated PNG frame has a zero duration; its playback time is undefined.");
                }

                // APNG: a zero denominator means hundredths of a second.
                uint denominator = pngDelay.Denominator == 0 ? 100 : pngDelay.Denominator;
                return checked((int)Math.Round(pngDelay.Numerator * 1000.0 / denominator, MidpointRounding.AwayFromZero));
            default:
                throw new InvalidOperationException($"'{format.Name}' frames carry no timing to retime.");
        }
    }
}
