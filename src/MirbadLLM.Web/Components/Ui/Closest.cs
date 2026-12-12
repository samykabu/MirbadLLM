namespace MirbadLLM.Web.Components.Ui;

/// <summary>
/// The names closest to one that was not found (Not found: "Closest names in this fleet", "Closest pages"). Closeness
/// is the share of the wanted name's letter pairs that a candidate's words contain, which finds a typing mistake
/// ("coder-31b" for "coder-30b") and a part of an address ("/benchmark/saved-run" for Saved runs) alike.
/// </summary>
public static class Closest
{
    /// <summary>The closest candidates first, at most <paramref name="take"/>, and only those that share more than half of the pairs.</summary>
    /// <param name="wanted">The name or address that was not found.</param>
    /// <param name="candidates">What exists.</param>
    /// <param name="words">Everything a candidate is known by (its id, its name, its address), in one string.</param>
    /// <param name="take">How many to return.</param>
    public static IReadOnlyList<T> To<T>(string wanted, IEnumerable<T> candidates, Func<T, string> words, int take = 3)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(words);
        var pairs = Pairs(wanted);
        if (pairs.Count == 0)
        {
            return [];
        }

        return [.. candidates
            .Select(c => (Item: c, Share: (double)pairs.Count(Pairs(words(c)).Contains) / pairs.Count))
            .Where(x => x.Share > 0.5)
            .OrderByDescending(x => x.Share)
            .Take(take)
            .Select(x => x.Item)];
    }

    // The pairs of neighbouring letters and digits of each word, lower case; a word of one character is itself.
    private static HashSet<string> Pairs(string text)
    {
        var pairs = new HashSet<string>(StringComparer.Ordinal);
        foreach (string word in new string([.. text.Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ')])
                     .Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (word.Length == 1)
            {
                pairs.Add(word);
            }

            for (int i = 0; i + 1 < word.Length; i++)
            {
                pairs.Add(word.Substring(i, 2));
            }
        }

        return pairs;
    }
}
