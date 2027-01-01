using Prdb.Fab.Infrastructure.Sync;

namespace Prdb.Fab.Host.Catalogue;

/// <summary>
/// The route a grid asks for a picture on. ADR 0030: the grid asks the tool,
/// never the CDN.
/// </summary>
/// <remarks>
/// <para>
/// The one route in this application that is not ADR 0040's shape, and
/// deliberately: it answers with bytes rather than with a typed verdict, because
/// what asks for it is an <c>&lt;img&gt;</c> tag rather than the generated
/// client. So there is nothing here for the frontend's types to carry — the
/// address is the contract, and an empty answer tells the browser to draw the
/// no-artwork tile without recording a failed resource request.
/// </para>
/// <para>
/// <strong>Named by the video and not by the image.</strong> A caller listing a
/// grid holds video ids; which image is that video's is ADR 0027's choice and
/// belongs on this side of the line. It also means a changed choice needs no
/// change in the browser — the same address answers with the new picture.
/// </para>
/// <para>
/// <strong>It may fetch, and that is the first page request in this tool that
/// does network I/O.</strong> What keeps it from being the first that can hang
/// is the artwork transport's short timeout and this returning nothing rather
/// than waiting. It spends no prdb budget, so ADR 0018's rule that refreshing
/// never causes work is intact.
/// </para>
/// </remarks>
public static class ArtworkEndpoints
{
    /// <summary>
    /// How long a browser may keep an image before asking again.
    /// </summary>
    /// <remarks>
    /// A year, and <c>immutable</c> with it. The answer under one address
    /// changes only when prdb publishes a different first image, which for a CDN
    /// image already published is vanishingly rare and stale rather than wrong
    /// when it happens. ADR 0059 measured what the day this replaced was buying,
    /// which was nothing: it holds a grid for one session and expires before a
    /// person who logs in every two or three days comes back, so every visit
    /// re-fetched every tile through the server. A horizon that does not outlive
    /// the gap between two visits is a horizon nobody is on the near side of.
    /// </remarks>
    public const int CacheSeconds = 365 * 24 * 60 * 60;

    /// <summary>
    /// How long a browser may remember that prdb has no image for a Video.
    /// </summary>
    /// <remarks>
    /// A week. This is the Catalogue's answer rather than this minute's — prdb
    /// publishes no image, or publishes one whose URL was found dead — and it is
    /// the answer for thousands of Videos at a time on a Catalogue this size.
    /// Not forever, because a repair pass may yet read an image onto a row that
    /// had none; a week is long enough that the tiles stop reaching the server
    /// and short enough that one eventually shows up.
    /// </remarks>
    public const int SettledAbsenceSeconds = 7 * 24 * 60 * 60;

    /// <summary>
    /// How long a browser may remember an absence that is about this attempt
    /// rather than about the Video: a CDN that did not answer inside the
    /// artwork transport's timeout, or bytes that were not on disk after all.
    /// </summary>
    public const int AbsentCacheSeconds = 5 * 60;

    public static void MapArtwork(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/artwork/{videoId:long}", async (
            long videoId,
            ArtworkCache cache,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var answer = await cache.ServeAsync(videoId, cancellationToken);

            if (answer.Served is not { } served)
            {
                // The same thing to a grid — draw the tile — and two different
                // things to the browser, which is the whole of why the cache
                // says which of them this is.
                http.Response.Headers.CacheControl = Absence(answer);
                return Results.NoContent();
            }

            http.Response.Headers.CacheControl = Present;

            return Results.Stream(served.Bytes, served.MediaType);
        })
        .WithTags("Artwork");

        // What a card shows where the route above has nothing: a picture a prdb
        // user made of this Video (ADR 0075). An address of its own, because a
        // browser may keep that route's absence for a week and its picture for
        // a year, and a moderated picture may be kept for minutes. Once prdb has
        // a picture of its own, this answers with that one: a browser still
        // holding the absence would otherwise show nothing at all.
        routes.MapGet("/api/artwork/{videoId:long}/stand-in", async (
            long videoId,
            UserPreviews previews,
            PreviewAssetCache cache,
            ArtworkCache artwork,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var served = await previews.StandInAsync(videoId, cancellationToken) is { } row
                ? (await cache.ServeAsync(row.PrdbId, PreviewAssetCache.VersionOf(row), vtt: false, cancellationToken)).Served
                : (await artwork.ServeAsync(videoId, cancellationToken)).Served;

            http.Response.Headers.CacheControl = Kept;

            return served is null ? Results.NoContent() : Results.Stream(served.Bytes, served.MediaType);
        })
        .WithTags("Artwork");

        // One named picture, for a Preview's gallery (ADR 0060). Addressed by
        // the image rather than by the Video, because a gallery was told which
        // pictures there are and a position moves when prdb publishes another.
        routes.MapGet("/api/artwork/images/{imageId:guid}", async (
            Guid imageId,
            ArtworkCache cache,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var answer = await cache.ServeImageAsync(imageId, cancellationToken);

            if (answer.Served is not { } served)
            {
                http.Response.Headers.CacheControl = Absence(answer);
                return Results.NoContent();
            }

            http.Response.Headers.CacheControl = Present;

            return Results.Stream(served.Bytes, served.MediaType);
        })
        .WithTags("Artwork");

        // One half of one user preview's asset, at the version the caller was
        // told about (ADR 0061). Two things make this different from the two
        // routes above, and both come from the population being moderated: the
        // version is in the address, because a sprite and its WebVTT must never
        // be served from different ones; and the answer is cacheable for
        // minutes rather than a year, because a withdrawal has to be able to
        // take effect.
        routes.MapGet("/api/previews/{previewId:guid}/{version}/{half}", async (
            Guid previewId,
            string version,
            string half,
            PreviewAssetCache cache,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            if (half is not ("image" or "vtt"))
            {
                return Results.NotFound();
            }

            var answer = await cache.ServeAsync(previewId, version, half == "vtt", cancellationToken);

            if (answer.Served is not { } served)
            {
                http.Response.Headers.CacheControl = Withheld(answer);

                return Results.NoContent();
            }

            http.Response.Headers.CacheControl = Kept;

            return Results.Stream(served.Bytes, served.MediaType);
        })
        .WithTags("Artwork");

        routes.MapGet("/api/artwork/actors/{actorId:guid}", async (
            Guid actorId,
            ActorArtworkCache cache,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var answer = await cache.ServeAsync(actorId, cancellationToken);
            if (answer.Served is not { } served)
            {
                http.Response.Headers.CacheControl = Absence(answer);
                return Results.NoContent();
            }

            http.Response.Headers.CacheControl = Present;
            return Results.Stream(served.Bytes, served.MediaType);
        }).WithTags("Artwork");
    }

    /// <summary>
    /// How long a browser may keep a user preview, or the knowledge that there
    /// is none.
    /// </summary>
    /// <remarks>
    /// Five minutes, against the year an <c>images[]</c> picture gets. The
    /// bytes under one of these addresses are as immutable as any other — the
    /// version is in the address — but the <em>permission</em> to show them is
    /// not: a moderator can withdraw a user preview at any time, and this tool
    /// learns about it within the hour and stops serving it. A cache horizon
    /// that outlived the withdrawal would make the revocation this whole
    /// population is built around a thing the server believes and the browser
    /// ignores. Long enough to carry a gallery being scrolled back and forth,
    /// short enough that a removed picture is gone in minutes.
    /// </remarks>
    public const int RevocableSeconds = 5 * 60;

    /// <summary>What a browser may do with an image it has been given.</summary>
    private static string Present => $"private, max-age={CacheSeconds}, immutable";

    /// <summary>What a browser may do with a user preview it has been given.</summary>
    private static string Kept => $"private, max-age={RevocableSeconds}";

    /// <summary>
    /// The same, for an absence — including a settled one, because nothing
    /// about this population is settled for long.
    /// </summary>
    private static string Withheld(PreviewAssetAnswer answer) =>
        answer.AbsenceStands ? $"private, max-age={RevocableSeconds}" : $"private, max-age={AbsentCacheSeconds}";

    /// <summary>What a browser may do with a tile it has not been given.</summary>
    private static string Absence(ArtworkAnswer answer) =>
        $"private, max-age={(answer.AbsenceStands ? SettledAbsenceSeconds : AbsentCacheSeconds)}";
}
