using MirbadLLM.Web;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names

/// <summary>
/// The one date of option C (owner's answer 3 on phase 4, review XC-09): "9 Dec 21:40" in the controller's local time,
/// the year only when it is not this year; the full time (<see cref="UiFormat.RunTime"/>) is the tooltip.
/// </summary>
public sealed class UiFormatDateTests
{
    // 21:40 on 9 Dec 2026 in this machine's own zone, whatever it is.
    private static DateTimeOffset LocalAt(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeZoneInfo.Local.GetUtcOffset(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified)));

    [Fact]
    public void ThisYear_IsDayMonthAndTime()
    {
        var at = LocalAt(2026, 12, 9, 21, 40);
        Assert.Equal("9 Dec 21:40", UiFormat.ShortDate(at, at.AddDays(2)));
        Assert.Equal("31 Jan 07:05", UiFormat.ShortDate(LocalAt(2026, 1, 31, 7, 5), at)); // no leading zero on the day, two digits on the hour
    }

    [Fact]
    public void AnotherYear_AddsTheYear()
    {
        var at = LocalAt(2026, 12, 9, 21, 40);
        Assert.Equal("9 Dec 2026 21:40", UiFormat.ShortDate(at, at.AddYears(1)));
        Assert.Equal("9 Dec 2026 21:40", UiFormat.ShortDate(at, at.AddYears(-1))); // a date ahead of the clock too
    }

    [Fact]
    public void TheDate_IsInLocalTime_WhateverOffsetItCameWith()
    {
        var local = LocalAt(2026, 6, 15, 10, 30);
        // The same instant written with another offset (UTC, or +05:00 when this machine runs in UTC) prints the same.
        var elsewhere = local.ToOffset(local.Offset == TimeSpan.Zero ? TimeSpan.FromHours(5) : TimeSpan.Zero);
        Assert.NotEqual(local.Hour, elsewhere.Hour);
        Assert.Equal("15 Jun 10:30", UiFormat.ShortDate(elsewhere, local));

        // At the turn of the year the year is the local one: an instant that is already next year in UTC but still
        // this year here (or the reverse) follows the local calendar.
        var newYearsEve = LocalAt(2026, 12, 31, 23, 30);
        Assert.Equal("31 Dec 23:30", UiFormat.ShortDate(newYearsEve.ToUniversalTime(), newYearsEve));
    }

    [Fact]
    public void TheTooltip_IsTheFullTime()
    {
        var at = LocalAt(2026, 12, 9, 21, 40);
        string full = UiFormat.RunTime(at);
        Assert.StartsWith("2026-12-09 21:40", full, StringComparison.Ordinal);
        Assert.Equal(at.Offset == TimeSpan.Zero ? "2026-12-09 21:40 UTC" : "2026-12-09 21:40", full);
    }
}
