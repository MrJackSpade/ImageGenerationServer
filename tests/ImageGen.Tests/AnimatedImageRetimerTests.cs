using ImageGen.Application.Media;
using ImageGen.Domain;
using ImageGen.Media;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace ImageGen.Tests;

/// <summary>
/// Animated GIF/WebP/PNG references are clips. MiniMax-H3 reads reference-video frames at 24 fps with no timing
/// attached, so a variable-delay GIF has to be resampled by timestamp — and losslessly, since the frames condition the
/// model. Before this, a GIF reference was an "image" and the node kept only its first frame.
/// </summary>
public sealed class AnimatedImageRetimerTests
{
    private static readonly MediaProcessor Media = new(new MediaOptions());

    private static readonly Rgba32[] Palette = [new(255, 0, 0), new(0, 255, 0), new(0, 0, 255), new(255, 255, 0)];

    /// <summary>A GIF whose frame <c>i</c> is a solid <see cref="Palette"/>[i] shown for <paramref name="hundredths"/>[i].</summary>
    private static byte[] AnimatedGif(int width, int height, params int[] hundredths)
    {
        using Image<Rgba32> image = new(width, height, Palette[0]);
        image.Frames.RootFrame.Metadata.GetGifMetadata().FrameDelay = hundredths[0];
        for (int i = 1; i < hundredths.Length; i++)
        {
            using Image<Rgba32> next = new(width, height, Palette[i]);
            ImageFrame<Rgba32> added = image.Frames.AddFrame(next.Frames.RootFrame);
            added.Metadata.GetGifMetadata().FrameDelay = hundredths[i];
        }

        using MemoryStream ms = new();
        image.Save(ms, new GifEncoder());
        return ms.ToArray();
    }

    private static byte[] AnimatedWebp()
    {
        using Image<Rgba32> image = new(8, 8, Palette[0]);
        image.Frames.RootFrame.Metadata.GetWebpMetadata().FrameDelay = 100;
        using Image<Rgba32> next = new(8, 8, Palette[1]);
        image.Frames.AddFrame(next.Frames.RootFrame).Metadata.GetWebpMetadata().FrameDelay = 100;
        using MemoryStream ms = new();
        image.Save(ms, new WebpEncoder { FileFormat = WebpFileFormatType.Lossless });
        return ms.ToArray();
    }

    private static byte[] Still(SixLabors.ImageSharp.Formats.IImageEncoder encoder)
    {
        using Image<Rgba32> image = new(8, 8, Palette[0]);
        using MemoryStream ms = new();
        image.Save(ms, encoder);
        return ms.ToArray();
    }

    [Fact]
    public void Each_output_instant_shows_the_source_frame_on_screen_then() =>
        // 100 + 200 + 50 ms = 350 ms → ceil(8.4) = 9 frames at 24 fps; the 50 ms tail frame still appears (t = 333 ms).
        Assert.Equal([0, 0, 0, 1, 1, 1, 1, 1, 2], AnimatedImageRetimer.SourceFrameIndices([100, 200, 50], 24));

    [Fact]
    public void An_instant_exactly_on_a_frame_boundary_shows_the_later_frame() =>
        // 125 ms is exactly output frame 3 at 24 fps (3 / 24 s).
        Assert.Equal([0, 0, 0, 1, 1, 1], AnimatedImageRetimer.SourceFrameIndices([125, 125], 24));

    [Fact]
    public void Undefined_durations_and_rates_are_refused()
    {
        _ = Assert.ThrowsAny<ArgumentException>(() => AnimatedImageRetimer.SourceFrameIndices([100, 0], 24));
        _ = Assert.ThrowsAny<ArgumentException>(() => AnimatedImageRetimer.SourceFrameIndices([], 24));
        _ = Assert.ThrowsAny<ArgumentException>(() => AnimatedImageRetimer.SourceFrameIndices([100], 0));
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 100)]
    [InlineData(2, 20)]
    [InlineData(7, 70)]
    public void Gif_delays_are_read_the_way_browsers_play_them(int hundredths, int expectedMs) =>
        Assert.Equal(expectedMs, AnimatedImageRetimer.GifDelayMs(hundredths));

    [Fact]
    public void Only_timed_multi_frame_images_are_animated()
    {
        Assert.True(Media.IsAnimatedImage(AnimatedGif(8, 8, 10, 10)));
        Assert.True(Media.IsAnimatedImage(AnimatedWebp()));
        Assert.False(Media.IsAnimatedImage(AnimatedGif(8, 8, 10)));
        Assert.False(Media.IsAnimatedImage(Still(new PngEncoder())));
        Assert.False(Media.IsAnimatedImage(Still(new WebpEncoder())));
    }

    [Fact]
    public async Task A_variable_delay_gif_becomes_a_lossless_constant_rate_apng_at_its_real_duration()
    {
        // Odd dimensions on purpose: the frames must come through untouched, never resized to an even size.
        byte[] gif = AnimatedGif(33, 17, 10, 20, 5);

        byte[] apng = await Media.RetimeAnimatedImageAsync(gif, 24, CancellationToken.None);

        // A full decode, not Image.Identify: ImageSharp 3.1.12's header-only identify rejects every APNG (PIL-written
        // ones too) while its decoder reads them. ComfyUI loads this file with PIL, which reads it frame-exact.
        using Image<Rgba32> clip = Image.Load<Rgba32>(apng);
        _ = Assert.IsType<PngFormat>(clip.Metadata.DecodedImageFormat);
        Assert.Equal((33, 17), (clip.Width, clip.Height));
        int[] expected = [0, 0, 0, 1, 1, 1, 1, 1, 2];
        Assert.Equal(expected.Length, clip.Frames.Count);
        for (int f = 0; f < expected.Length; f++)
        {
            Assert.Equal(Palette[expected[f]], clip.Frames[f][16, 8]);
            Assert.Equal(new Rational(1, 24), clip.Frames[f].Metadata.GetPngMetadata().FrameDelay);
        }
    }

    [Fact]
    public async Task A_still_image_is_not_retimed()
    {
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Media.RetimeAnimatedImageAsync(AnimatedGif(8, 8, 10), 24, CancellationToken.None));
    }

    [Fact]
    public void An_animated_image_is_a_video_reference_and_a_still_stays_an_image()
    {
        Assert.Equal(ReferenceKind.Video, ReferenceMedia.KindOf(Media, AnimatedGif(8, 8, 10, 10), "image/gif"));
        Assert.Equal(ReferenceKind.Image, ReferenceMedia.KindOf(Media, AnimatedGif(8, 8, 10), "image/gif"));
        Assert.Equal(ReferenceKind.Image, ReferenceMedia.KindOf(Media, Still(new PngEncoder()), "image/png"));
        // Non-image families are decided by content type alone; their bytes are never image-decoded.
        Assert.Equal(ReferenceKind.Audio, ReferenceMedia.KindOf(Media, [1, 2, 3], "audio/wav"));
        Assert.Equal(ReferenceKind.Video, ReferenceMedia.KindOf(Media, [1, 2, 3], "video/mp4"));
        Assert.Null(ReferenceMedia.KindOf(Media, [1, 2, 3], "application/octet-stream"));

        Assert.True(ReferenceMedia.IsAnimatedImageClip(ReferenceKind.Video, "image/gif"));
        Assert.False(ReferenceMedia.IsAnimatedImageClip(ReferenceKind.Video, "video/mp4"));
        Assert.False(ReferenceMedia.IsAnimatedImageClip(ReferenceKind.Image, "image/gif"));
    }
}
