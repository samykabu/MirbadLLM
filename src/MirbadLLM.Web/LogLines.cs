using System.Text.RegularExpressions;

namespace MirbadLLM.Web;

/// <summary>The level a log line says it has.</summary>
public enum LogLineLevel
{
    /// <summary>The line carries no warning or error word (an INFO line, a line that continues another).</summary>
    None,

    /// <summary>The line carries WARNING or WARN.</summary>
    Warning,

    /// <summary>The line carries ERROR, CRITICAL or FATAL.</summary>
    Error,
}

/// <summary>One line on the Logs page.</summary>
/// <param name="Number">Its number on the page, counted from the first line the page received; the render key.</param>
/// <param name="Text">The line as the runtime printed it.</param>
/// <param name="At">When the master received it. The runtime's own time, when it prints one, is part of the text.</param>
/// <param name="Level">The level word it carries.</param>
/// <param name="Note">True for a line the page wrote itself (where the stream was joined again), not the runtime.</param>
public readonly record struct LogLine(long Number, string Text, DateTimeOffset At, LogLineLevel Level, bool Note = false);

/// <summary>
/// What the Logs page works out from a line's text. The product has no level per line: a runtime prints lines, and the
/// node hands them on as text. So a level is the level word a line carries, and a line that continues an error
/// without such a word (the lines of a traceback) has none.
/// </summary>
public static partial class LogLines
{
    /// <summary>The level word a line carries: Python logging and uvicorn (ERROR, WARNING, CRITICAL), llama.cpp and Go style (WARN, FATAL, level=error).</summary>
    public static LogLineLevel Level(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return ErrorWord().IsMatch(line) ? LogLineLevel.Error : WarningWord().IsMatch(line) ? LogLineLevel.Warning : LogLineLevel.None;
    }

    /// <summary>How often <paramref name="find"/> is in <paramref name="line"/>, whatever the case.</summary>
    public static int Count(string line, string find)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (string.IsNullOrEmpty(find))
        {
            return 0;
        }

        int count = 0;
        for (int at = line.IndexOf(find, StringComparison.OrdinalIgnoreCase); at >= 0; at = line.IndexOf(find, at + find.Length, StringComparison.OrdinalIgnoreCase))
        {
            count++;
        }

        return count;
    }

    /// <summary>The line cut into the parts that match <paramref name="find"/> and the parts between them, in order.</summary>
    public static IEnumerable<(string Text, bool Match)> Parts(string line, string find)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (string.IsNullOrEmpty(find))
        {
            yield return (line, false);
            yield break;
        }

        int from = 0;
        for (int at = line.IndexOf(find, StringComparison.OrdinalIgnoreCase); at >= 0; at = line.IndexOf(find, from, StringComparison.OrdinalIgnoreCase))
        {
            if (at > from)
            {
                yield return (line[from..at], false);
            }

            yield return (line.Substring(at, find.Length), true);
            from = at + find.Length;
        }

        if (from < line.Length)
        {
            yield return (line[from..], false);
        }
    }

    [GeneratedRegex(@"\b(?:ERROR|CRITICAL|FATAL)\b|\blevel=(?:error|fatal)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ErrorWord();

    [GeneratedRegex(@"\b(?:WARNING|WARN)\b|\blevel=warn(?:ing)?\b", RegexOptions.CultureInvariant)]
    private static partial Regex WarningWord();
}
