using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace KdpPublish.Core;

/// <summary>
/// <c>--tour</c>'s invented sample books, for every front end: the panel shows these instead of
/// the manifest, with drawn covers, and never connects to KDP or the KDP store.
/// </summary>
public static class TourBooks
{
    private sealed record TourBook(string Code, string Title, string Universe, int Version, int? PublishedVersion,
        string Status, bool Ready, string? PublishedAt, string Description);

    private static readonly TourBook[] Books =
    [
        new("LTH", "The Lighthouse at Hollow Tide", "sample", 4, 4, "Published", true, "2026-11-02T15:10:00Z",
            "SAMPLE BOOK - fictional title for the demo.\n\nA keeper who never sleeps, a lamp that never goes out, and a tide that keeps bringing back the same ship."),
        new("BRV", "Brass Ravens of Velmor", "sample", 7, 5, "Published", true, "2026-10-21T18:40:00Z",
            "SAMPLE BOOK - fictional title for the demo.\n\nClockwork birds carry the city's secrets, until one of them starts delivering the wrong ones."),
        new("QSE", "A Quiet Star Engine", "sample", 2, null, "Draft", true, null,
            "SAMPLE BOOK - fictional title for the demo.\n\nThe last engineer aboard a drifting ark learns the engine has been listening."),
        new("MOS", "Map of Small Storms", "demo", 1, null, "WorkInProgress", false, null,
            "SAMPLE BOOK - fictional title for the demo.\n\nA cartographer charts weather that only exists inside one old house."),
        new("GLD", "The Gilded Orchard", "demo", 3, 3, "Published", true, "2026-09-14T12:05:00Z",
            "SAMPLE BOOK - fictional title for the demo.\n\nEvery apple in the orchard is worth a fortune, and every one is cursed."),
    ];

    private static readonly string[] CoverColors = ["#2b4c7e", "#7e2b4c", "#2b7e5a", "#6b5a2b", "#4c2b7e"];

    public static int Count => Books.Length;

    /// <summary>The sample books as the panel's table rows (the shape of <see cref="PublishingDesk.ManifestRows"/>).</summary>
    public static JsonArray Rows()
    {
        var rows = new JsonArray();
        foreach (var b in Books)
        {
            rows.Add(new JsonObject
            {
                ["code"] = b.Code,
                ["title"] = b.Title,
                ["universe"] = b.Universe,
                ["version"] = b.Version,
                ["localPublishMarker"] = b.PublishedVersion is int pv ? new JsonObject { ["version"] = pv, ["file"] = $"{b.Code}-v{pv}.epub" } : null,
                ["publicationStatus"] = b.Status,
                ["needsRepublish"] = b.PublishedVersion is int p && p < b.Version,
                ["readyToPublish"] = b.Ready,
                ["kdpPublishedAt"] = b.PublishedAt,
                ["description"] = b.Description,
                ["heldButLive"] = false,
            });
        }
        return rows;
    }

    /// <summary>A drawn SVG cover for the sample book as a data: URI; null for any other code.</summary>
    public static string? CoverDataUri(string code)
    {
        var index = Array.FindIndex(Books, b => b.Code == code);
        if (index < 0) return null;
        var title = WebUtility.HtmlEncode(Books[index].Title);
        var color = CoverColors[index % CoverColors.Length];
        var svg = $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="400" height="600" viewBox="0 0 400 600">
            <rect width="400" height="600" fill="{color}"/>
            <rect x="20" y="20" width="360" height="560" fill="none" stroke="#ffffff55" stroke-width="2"/>
            <foreignObject x="40" y="160" width="320" height="240"><div xmlns="http://www.w3.org/1999/xhtml"
              style="color:#fff;font:bold 34px Georgia,serif;text-align:center">{title}</div></foreignObject>
            <text x="200" y="540" fill="#ffffffaa" font-family="Segoe UI,sans-serif" font-size="18" text-anchor="middle">SAMPLE COVER</text>
            </svg>
            """;
        return "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
    }
}
