using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Prdb.Fab.Core.Filing;
using Prdb.Fab.Core.ReleaseDiscovery;
using Prdb.Fab.Core.Sync;
using Prdb.Fab.Infrastructure.Connections;
using Prdb.Fab.Infrastructure.Persistence;
using Prdb.Fab.Infrastructure.Sync;
using Prdb.Hashing;
using Prdb.Sdk.Generated.Models;

namespace Prdb.Fab.Infrastructure.Filing;

/// <summary>
/// One question to prdb about a batch of already-probed files, without reopening
/// them, and what its answers make of each.
/// </summary>
public sealed class ArrivalIdentifier(
    FabDbContext context,
    PrdbGateway prdb,
    VideoDetails details,
    CatalogueRows catalogue,
    TimeProvider time,
    ILogger<ArrivalIdentifier> logger)
{
    public const int BatchSize = 200;
    private static readonly TimeSpan OutcomeWindow = TimeSpan.FromDays(7);

    /// <param name="workSet">
    /// The files this question is for. Read once to ask and again to apply, so
    /// that a file a person decides while prdb is answering keeps their decision.
    /// </param>
    /// <returns>How many files were asked about.</returns>
    public async Task<int> IdentifyAsync(
        IQueryable<ArrivingFileRow> workSet,
        PrdbWork work,
        CancellationToken cancellationToken)
    {
        var submitted = await workSet
            .AsNoTracking()
            .OrderBy(row => row.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var apiKey = await context.Installation
            .Select(row => row.PrdbApiKey)
            .SingleAsync(cancellationToken);

        if (submitted.Count == 0 || string.IsNullOrWhiteSpace(apiKey))
        {
            return 0;
        }

        // Nothing durable is changed before this governed call. Deferral can
        // therefore leave every row byte-for-byte as it was.
        var response = await prdb.AskAsync(
            apiKey,
            work,
            (client, token) => client.Videos.Identify.PostAsync(
                new IdentifyVideosRequest
                {
                    IncludeVideoDetails = true,
                    Files =
                    [
                        .. submitted.Select(arrival => new IdentifyVideoFileDto
                        {
                            Ref = arrival.Id.ToString("D"),
                            Filename = arrival.ArrivedName,
                            Filesize = arrival.SizeBytes,
                            OsHash = arrival.OsHash is { } hash ? FileHashes.ForPrdbLookup(hash) : null,
                            PHash = null,
                        }),
                    ],
                },
                cancellationToken: token),
            cancellationToken);

        var answers = response?.Results ?? throw new InvalidOperationException(
            "prdb answered Arrival Identification without results.");
        var byReference = answers
            .Where(answer => answer.Ref is not null)
            .ToDictionary(answer => answer.Ref!, StringComparer.Ordinal);
        if (answers.Count != submitted.Count
            || submitted.Any(arrival => !byReference.ContainsKey(arrival.Id.ToString("D"))))
        {
            throw new InvalidOperationException(
                "prdb did not return exactly one Arrival Identification result per submitted file.");
        }

        foreach (var answer in answers)
        {
            if (answer.Video is not null)
            {
                await details.WriteAsync(answer.Video, cancellationToken);
            }
        }

        var referencedVideos = answers
            .SelectMany(answer => answer.Candidates ?? [])
            .Concat(answers.Select(answer => answer.VideoId))
            .Concat(answers.Select(answer => answer.Video?.Id))
            .OfType<Guid>()
            .Distinct()
            .ToArray();
        foreach (var videoId in referencedVideos)
        {
            await catalogue.VideoAsync(videoId, title: null, releaseDate: null, cancellationToken);
        }

        // The write lock is taken before the rows are read again, so nothing a
        // person does can come between that reading and what is written.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var submittedIds = submitted.Select(arrival => arrival.Id).ToArray();
        var arrivals = await workSet
            .AsTracking()
            .Where(row => submittedIds.Contains(row.Id))
            .ToListAsync(cancellationToken);
        var unmatched = await context.UnmatchedFiles
            .AsTracking()
            .Where(row => submittedIds.Contains(row.ArrivingFileId))
            .ToDictionaryAsync(row => row.ArrivingFileId, cancellationToken);

        var now = time.GetUtcNow();
        await context.IdentificationOutcomes
            .Where(outcome => outcome.At < now - OutcomeWindow)
            .ExecuteDeleteAsync(cancellationToken);

        var arrivalIds = arrivals.Select(arrival => arrival.Id).ToArray();
        await context.ArrivingFileCandidates
            .Where(candidate => arrivalIds.Contains(candidate.ArrivingFileId))
            .ExecuteDeleteAsync(cancellationToken);

        var admitted = await context.GateAdmissions
            .Where(row => row.Gate == AfterDownloadGate.Name)
            .Select(row => row.Confidence)
            .ToHashSetAsync(cancellationToken);

        foreach (var arrival in arrivals)
        {
            await ApplyAsync(
                arrival,
                byReference[arrival.Id.ToString("D")],
                admitted,
                unmatched.GetValueOrDefault(arrival.Id),
                now,
                cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation(
            "prdb answered for {Count} arriving Video File(s); {Unmatched} still have no match.",
            submitted.Count,
            arrivals.Count(arrival => arrival.Reason is not null && arrival.VideoId is null));

        return submitted.Count;
    }

    private async Task ApplyAsync(
        ArrivingFileRow arrival,
        IdentifyVideoResultDto answer,
        IReadOnlySet<IdentificationConfidence> admitted,
        UnmatchedFileRow? unmatched,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var askedAgain = arrival.Reason is not null;
        var candidates = (answer.Candidates ?? []).OfType<Guid>().Distinct().ToArray();

        if (answer.Site?.Id is { } siteId)
        {
            await catalogue.SiteAsync(siteId, answer.Site.Title, network: null, cancellationToken);
        }

        var videoId = answer.VideoId ?? answer.Video?.Id;
        var confidence = Confidence(answer.Confidence);
        var matchedBy = Rung(answer.MatchedBy);
        var mayFile = AfterDownloadGate.Admits(videoId, confidence, matchedBy, admitted);
        var sameAgain = askedAgain
            && !mayFile
            && candidates.Length == 0
            && videoId == arrival.VideoId
            && (videoId is null || confidence == arrival.Confidence);

        // Several candidates are a person's question, and what the gate lets
        // through needs no other answer. Everything else is asked about again.
        if (mayFile || candidates.Length > 0)
        {
            if (unmatched is not null)
            {
                context.UnmatchedFiles.Remove(unmatched);
            }
        }
        else
        {
            if (unmatched is null)
            {
                unmatched = new UnmatchedFileRow { ArrivingFileId = arrival.Id };
                context.UnmatchedFiles.Add(unmatched);
            }

            unmatched.Asks = sameAgain ? unmatched.Asks + 1 : 1;
            unmatched.DueAt = now + UnmatchedFiles.NextAskAfter(unmatched.Asks);
        }

        if (sameAgain)
        {
            // The same answer again. It is not an outcome of the gate either: a
            // week of repeated questions would otherwise be read on the status
            // page as a week of failed Identifications.
            arrival.MatchedBy = videoId is null ? arrival.MatchedBy : matchedBy;
            arrival.SiteId = answer.Site?.Id ?? arrival.SiteId;
            return;
        }

        arrival.VideoId = videoId;
        arrival.Confidence = confidence;
        arrival.MatchedBy = matchedBy;
        arrival.SiteId = answer.Site?.Id;

        foreach (var candidate in candidates)
        {
            context.ArrivingFileCandidates.Add(new ArrivingFileCandidateRow
            {
                ArrivingFileId = arrival.Id,
                VideoId = candidate,
            });
        }

        arrival.State = mayFile
            ? ArrivingFileState.AwaitingFiling
            : ArrivingFileState.AwaitingIdentification;
        arrival.Reason = mayFile ? null : ArrivingFileReason.Unidentified;

        context.IdentificationOutcomes.Add(new IdentificationOutcomeRow
        {
            At = now,
            Gate = AfterDownloadGate.Name,
            Outcome = Outcome(answer, arrival.Confidence),
        });

        if (askedAgain && arrival.DownloadId is null)
        {
            await ReviseCollectionAsync(arrival.Id, cancellationToken);
        }
    }

    /// <summary>
    /// A file of the existing collection stands in a preview a person is
    /// reading, which is prepared again for what it now is.
    /// </summary>
    private async Task ReviseCollectionAsync(Guid id, CancellationToken cancellationToken)
    {
        var file = await context.CollectionFiles.AsTracking()
            .SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (file is null)
        {
            return;
        }

        if (await context.CollectionPreparations.AnyAsync(row => row.Phase == "Preview", cancellationToken))
        {
            await CollectionChanges.ReplanAsync(context, file, "prdb now answers differently for this file.", cancellationToken);
        }
        else
        {
            file.PreviewEvidence = null;
        }
    }

    private static string Outcome(IdentifyVideoResultDto answer, IdentificationConfidence? confidence)
    {
        if ((answer.VideoId ?? answer.Video?.Id) is not null && confidence is not null)
        {
            return confidence.Value.ToString();
        }

        if (answer.Confidence == (int)IdentificationConfidence.Ambiguous
            || answer.Candidates is { Count: > 0 })
        {
            return IdentificationConfidence.Ambiguous.ToString();
        }

        return answer.Site?.Id is not null ? "SiteOnly" : "Unknown";
    }

    private static IdentificationConfidence? Confidence(int? value) => value switch
    {
        null => null,
        0 => IdentificationConfidence.None,
        1 => IdentificationConfidence.Partial,
        2 => IdentificationConfidence.Probable,
        3 => IdentificationConfidence.Strong,
        4 => IdentificationConfidence.Exact,
        5 => IdentificationConfidence.Ambiguous,
        _ => throw new InvalidOperationException("prdb returned an unknown Identification confidence."),
    };

    private static IdentificationRung? Rung(int? value) => value switch
    {
        null => null,
        0 => IdentificationRung.OsHash,
        1 => IdentificationRung.PHash,
        2 => IdentificationRung.Filename,
        3 => IdentificationRung.ReleaseName,
        4 => IdentificationRung.Site,
        5 => IdentificationRung.Md5,
        6 => IdentificationRung.SiteDateTitle,
        _ => IdentificationRung.Unrecognised,
    };
}
