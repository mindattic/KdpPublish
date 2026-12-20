namespace KdpPublish.Core;

/// <summary>One ebook row as KDP's own bookshelf shows it right now.</summary>
public sealed record ShelfRow(string TitleId, string? Asin, string Title, string? Label, string? Stage, string? LiveState);
