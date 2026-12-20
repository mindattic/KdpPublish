using System.Text.Json;
using Prose.Core.Services;

namespace KdpPublish.Core;

/// <summary>What was recorded when KDP showed its weekly title-creation limit modal.</summary>
public sealed record CreationLimitState(DateTimeOffset HitAt, DateTimeOffset ResetsAt, string Message, string? Code);

/// <summary>
/// KDP's weekly title-creation limit (KP-T30). KDP caps how many brand-new titles an account can
/// create per format per week and resets it on Sunday at 12:00 AM UTC. Once hit, the limit is
/// recorded in %LocalAppData%\MindAttic\KdpPublish\title-creation-limit.json with its reset time,
/// and every book that would need a brand-new title is skipped until the reset. Updates to
/// existing titles and drafts KDP already has are not affected.
/// </summary>
public sealed class CreationLimit
{
    private static string StatePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MindAttic", "KdpPublish", "title-creation-limit.json");

    private CreationLimitState? state;
    private bool loaded;

    /// <summary>The recorded limit while it still applies; clears it once KDP's reset has passed.</summary>
    public CreationLimitState? Active()
    {
        if (!loaded)
        {
            loaded = true;
            try
            {
                if (File.Exists(StatePath))
                    state = JsonSerializer.Deserialize<CreationLimitState>(File.ReadAllText(StatePath), PublishingDesk.JsonOpts);
            }
            catch { state = null; }
        }
        if (state != null && DateTimeOffset.UtcNow >= state.ResetsAt)
        {
            state = null;
            try { File.Delete(StatePath); } catch { }
        }
        return state;
    }

    public CreationLimitState Record(string message, string? code)
    {
        var now = DateTimeOffset.UtcNow;
        state = new CreationLimitState(now, NextSundayMidnightUtc(now), message, code);
        loaded = true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
            File.WriteAllText(StatePath, JsonSerializer.Serialize(state, PublishingDesk.JsonOpts));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] ⚠ couldn't save the title-creation limit: {ex.Message}");
        }
        return state;
    }

    /// <summary>The panel header's banner, or null while no limit applies.</summary>
    public string? Banner() => Active() is { } limit
        ? $"KDP weekly new-title limit reached — new titles paused until {FormatReset(limit)}. Updates still run."
        : null;

    /// <summary>"Resets on Sunday at 12:00 AM UTC": the first Sunday midnight strictly after <paramref name="from"/>.</summary>
    public static DateTimeOffset NextSundayMidnightUtc(DateTimeOffset from)
    {
        var day = from.UtcDateTime.Date;
        var days = ((int)DayOfWeek.Sunday - (int)day.DayOfWeek + 7) % 7;
        if (days == 0) days = 7;
        return new DateTimeOffset(day.AddDays(days), TimeSpan.Zero);
    }

    public static string FormatReset(CreationLimitState s) =>
        s.ResetsAt.ToLocalTime().ToString("ddd MMM d, h:mm tt");

    /// <summary>The operator's own rule for a brand-new KDP title (KdpOperatorService.isNewListing):
    /// no ASIN, no titleId, no live link. A book KDP already holds a draft of resumes that draft.</summary>
    public static bool NeedsNewTitle(KdpManifestEntry e) =>
        string.IsNullOrWhiteSpace(e.Asin) && string.IsNullOrWhiteSpace(e.KdpTitleId) && string.IsNullOrWhiteSpace(e.PublishUrl);
}
