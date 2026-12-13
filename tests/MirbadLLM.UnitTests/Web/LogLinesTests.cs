using MirbadLLM.Web;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>What the Logs page works out from a line's text (redesign option C, changes.md 2.29): the level word a
/// line carries, and where the find box's text is in it.</summary>
public sealed class LogLinesTests
{
    [Theory]
    [InlineData("14:27:46 ERROR [serving_chat.py:257] Error in preprocessing prompt inputs", LogLineLevel.Error)]
    [InlineData("CRITICAL worker died", LogLineLevel.Error)]
    [InlineData("FATAL: cannot bind", LogLineLevel.Error)]
    [InlineData("time=2026-12-13 level=error msg=\"load failed\"", LogLineLevel.Error)]
    [InlineData("level=fatal msg=stop", LogLineLevel.Error)]
    [InlineData("14:27:23 WARNING [protocol.py:81] The following fields were ignored", LogLineLevel.Warning)]
    [InlineData("WARN slot busy", LogLineLevel.Warning)]
    [InlineData("level=warn msg=slow", LogLineLevel.Warning)]
    [InlineData("level=warning msg=slow", LogLineLevel.Warning)]
    [InlineData("WARNING: recovering from ERROR", LogLineLevel.Error)] // the worse word decides
    [InlineData("INFO [launcher.py:36] Route: /metrics, Methods: GET", LogLineLevel.None)]
    [InlineData("ValueError: This model's maximum context length is 32768 tokens.", LogLineLevel.None)] // a line that continues an error carries no level word
    [InlineData("INFO: \"POST /v1/chat/completions HTTP/1.1\" 500 Internal Server Error", LogLineLevel.None)]
    [InlineData("INFO ERROR_COUNT=0 WARNINGS=0", LogLineLevel.None)] // part of a longer word
    [InlineData("info: no errors, no warning", LogLineLevel.None)] // the word in a sentence, not a level
    [InlineData("", LogLineLevel.None)]
    public void Level_IsTheLevelWordTheLineCarries(string line, LogLineLevel expected) =>
        Assert.Equal(expected, LogLines.Level(line));

    [Theory]
    [InlineData("GPU KV cache usage: 30.4%, kv CACHE", "kv cache", 2)]
    [InlineData("aaaa", "aa", 2)] // matches do not overlap
    [InlineData("nothing here", "cuda", 0)]
    [InlineData("anything", "", 0)]
    [InlineData("", "x", 0)]
    public void Count_IsHowOftenTheTextIsInTheLine_WhateverTheCase(string line, string find, int expected) =>
        Assert.Equal(expected, LogLines.Count(line, find));

    [Fact]
    public void Parts_CutTheLineAtEveryMatch_AndKeepItsOwnLetters()
    {
        Assert.Equal(
            [("GPU ", false), ("KV cache", true), (" usage, ", false), ("kv CACHE", true)],
            LogLines.Parts("GPU KV cache usage, kv CACHE", "kv cache").ToArray());
        Assert.Equal([("aa", true), ("aa", true), ("b", false)], LogLines.Parts("aaaab", "aa").ToArray());
        Assert.Equal([("no match", false)], LogLines.Parts("no match", "cuda").ToArray());
        Assert.Equal([("whole line", false)], LogLines.Parts("whole line", "").ToArray());
    }

    [Theory]
    [InlineData("INFO a KV cache line with KV cache twice", "kv cache")]
    [InlineData("xxxx", "x")]
    [InlineData("tail match", "match")]
    [InlineData("", "x")]
    public void Parts_PutTogetherAreTheLine_AndTheirMatchesAreWhatCountSays(string line, string find)
    {
        var parts = LogLines.Parts(line, find).ToArray();

        Assert.Equal(line, string.Concat(parts.Select(p => p.Text)));
        Assert.Equal(LogLines.Count(line, find), parts.Count(p => p.Match));
    }
}
