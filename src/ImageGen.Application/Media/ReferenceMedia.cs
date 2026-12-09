using ImageGen.Domain;

namespace ImageGen.Application.Media;

/// <summary>
/// The one place a reference's media KIND is decided from what it actually is. The content type names the family
/// (<see cref="ReferenceKinds.Classify"/>), but an animated GIF, WebP or PNG is <c>image/*</c> while being a clip: as an
/// image reference only its first frame would ever be used. So a timed multi-frame image is a <see cref="ReferenceKind.Video"/>
/// — it counts against a workflow's video allowance, takes a <c>&lt;Video N&gt;</c> prompt tag, and is delivered to the
/// graph as frames. Upload, requeue validation and the render path all ask here, so they cannot disagree.
/// </summary>
public static class ReferenceMedia
{
    /// <summary>The reference kind of these bytes with this authoritative content type, or null when the content type
    /// is none of the three media families.</summary>
    public static ReferenceKind? KindOf(IMediaProcessor media, byte[] bytes, string? contentType)
    {
        _ = Ensure.NotNull(media);
        _ = Ensure.NotNull(bytes);
        ReferenceKind? family = ReferenceKinds.Classify(contentType);
        return family == ReferenceKind.Image && media.IsAnimatedImage(bytes) ? ReferenceKind.Video : family;
    }

    /// <summary>True when a <see cref="ReferenceKind.Video"/> reference is an animated image rather than a video
    /// container: it reaches the renderer as retimed frames, not as a file a video loader decodes.</summary>
    public static bool IsAnimatedImageClip(ReferenceKind kind, string? contentType) =>
        kind == ReferenceKind.Video && ReferenceKinds.Classify(contentType) == ReferenceKind.Image;
}
