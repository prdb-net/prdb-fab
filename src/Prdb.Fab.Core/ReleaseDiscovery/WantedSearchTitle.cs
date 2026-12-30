using System.Text;

namespace Prdb.Fab.Core.ReleaseDiscovery;

/// <summary>What an indexer is asked for when a Video is searched for directly.</summary>
/// <remarks>
/// Deliberately distinct from the local Screening form: this is read by an
/// indexer's tokeniser, while Screening compares two values this tool owns.
/// </remarks>
public static class WantedSearchTitle
{
    /// <summary>
    /// The query for a Video, or null where nothing it carries makes a safe one.
    /// </summary>
    /// <remarks>
    /// The title alone wherever it can stand alone. A Site spelled differently
    /// by the scene turns an answer into silence, so ADR 0073 only adds it to a
    /// title that would otherwise not be searched for at all.
    /// </remarks>
    public static string? QueryFor(string? title, string? site)
    {
        var words = Of(title);

        // "Mommy's" is one word, though it is sent as two.
        var joined = title?.Replace("'", string.Empty).Replace("\u2019", string.Empty);
        if (IsSearchable(Of(joined)))
        {
            return words;
        }

        // The title has to bring a word the Site does not. "Scene 3" does;
        // "3", or the Site's own name, would ask for everything the Site has.
        var siteWords = Of(site);
        var siteCarries = siteWords.Split(' ').ToHashSet(StringComparer.OrdinalIgnoreCase);
        var distinguishes = words
            .Split(' ')
            .Any(word => word.Any(char.IsLetter) && !siteCarries.Contains(word));
        var query = $"{siteWords} {words}";

        return distinguishes && IsSearchable(query) ? query : null;
    }

    private static string Of(string? title)
    {
        var query = new StringBuilder(title?.Length ?? 0);
        var separating = true;

        foreach (var character in title ?? string.Empty)
        {
            if (char.IsLetterOrDigit(character))
            {
                query.Append(character);
                separating = false;
            }
            else if (!separating)
            {
                query.Append(' ');
                separating = true;
            }
        }

        return query.ToString().Trim();
    }

    private static bool IsSearchable(string query)
    {
        var wordsWithLetters = query
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Count(word => word.Any(char.IsLetter));
        var characters = query.Count(character => !char.IsWhiteSpace(character));

        return wordsWithLetters >= 2 && characters >= 4;
    }
}
