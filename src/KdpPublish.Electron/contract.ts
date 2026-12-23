import { defineContract, t } from "@mindattic/electron-bridge/contract";

const utc = (text: string) => t.string().describe(`ISO 8601 UTC time: ${text}`);

/** One book of the checklist: a KdpManifestEntry plus what the bookshelf and this session's pass said about it. */
const manifestEntry = t.object({
  code: t.string().describe("The book's node code, e.g. MXG."),
  title: t.string(),
  universe: t.string().describe("The checklist group."),
  version: t.integer().describe("The manuscript's current version."),
  description: t.nullable(t.string().describe("description.txt, for the notes modal.")),
  readyToPublish: t.boolean().describe("Signed off by the owner; a held book is never published."),
  needsRepublish: t.boolean(),
  publicationStatus: t.string().describe(
    "Published, Outdated, Draft, WorkInProgress, Publishing, Unpublished, Live (unchecked) or Waiting (title limit).",
  ),
  statusNote: t.optional(t.nullable(t.string().describe("Why the status says what it does."))),
  kdpPublishedAt: t.nullable(utc("when KDP last published it.")),
  localPublishMarker: t.nullable(
    t.object({
      version: t.integer().describe("The version our last confirmed publish uploaded."),
      file: t.nullable(t.string()),
    }),
  ),
  kdpStatus: t.optional(t.nullable(t.string().describe("The bookshelf's own label, e.g. Live or In Review."))),
  kdpLiveState: t.optional(t.nullable(t.string())),
  shelfTitleId: t.optional(t.nullable(t.string())),
  kdpGroundTruthFilename: t.optional(t.nullable(t.string().describe("The live file this session's pass read off KDP."))),
  kdpGroundTruthLastModified: t.optional(t.nullable(t.string())),
  kdpGroundTruthCheckedAt: t.optional(t.nullable(utc("when the pass read it."))),
  kdpGroundTruthMatchesExpected: t.optional(t.nullable(t.boolean())),
  heldButLive: t.boolean().describe("Held back, yet live on KDP: the pass flags it and never acts on it."),
});

const codes = () => t.object({ codes: t.array(t.string()).describe("Node codes of the rows acted on.") });

/**
 * The one contract both sides are typed by: the renderer's host hooks and the UiHost's methods. Each method replaces
 * a WebView2 message of the WPF control panel and each state path a window.ssPanel call (docs/ELECTRON-PORT.md). In
 * --tour the UiHost serves sample books, and every method but cover answers without touching KDP or the store.
 */
export default defineContract({
  name: "KdpPublish",
  namespace: "KdpPublish.Contract",
  methods: {
    "kdppublish.run.start": {
      params: t.object({
        codes: t.optional(t.array(t.string()).describe("Only these books; the whole roster when left out.")),
      }),
      result: t.object({ started: t.boolean().describe("False when a run is already going.") }),
      description: "Starts the sequential reconciliation pass; progress arrives in kdppublish.run and kdppublish.log (was run-pass).",
    },
    "kdppublish.books.markUnpublished": {
      params: codes(),
      result: t.object({}),
      description: "Clears the books' local publication status after a manual takedown (was mark-unpublished).",
    },
    "kdppublish.books.signOff": {
      params: codes(),
      result: t.object({ changed: t.integer() }),
      description: "Marks the books ready to publish (was sign-off).",
    },
    "kdppublish.books.hold": {
      params: codes(),
      result: t.object({ changed: t.integer() }),
      description: "Holds the books back from publishing (was hold).",
    },
    "kdppublish.books.cover": {
      params: t.object({ code: t.string() }),
      result: t.object({
        dataUri: t.nullable(t.string().describe("cover.jpg as a data: URI; null when the book has none.")),
      }),
      description: "The book's cover for the preview modal (was get-cover and onCoverImage).",
    },
    "kdppublish.store.importJson": {
      params: t.object({
        fromDir: t.optional(t.string().describe("The folder to read, laid out as an export; tools/kdp when left out.")),
      }),
      result: t.object({ summary: t.string() }),
      description: "Merges a folder of KDP JSON into the KDP store, as prose --kdp-import (was import-json).",
    },
    "kdppublish.store.exportJson": {
      params: t.object({
        toDir: t.optional(
          t.string().describe("The folder to write; a new one under %LocalAppData%\\MindAttic\\Prose\\kdp-export when left out."),
        ),
      }),
      result: t.object({ folder: t.string(), summary: t.string() }),
      description: "Writes the KDP store out as JSON to a folder (was export-json).",
    },
    "kdppublish.kdp.navigate": {
      params: t.object({
        action: t.enum(["url", "back", "forward", "reload", "home"]),
        url: t.optional(t.string().describe("The typed address, for action url.")),
      }),
      result: t.object({
        blockedReason: t.nullable(t.string().describe("Why navigation is locked (a run or a shelf scan); null when done.")),
      }),
      description: "The KDP pane's address bar: navigates unless a run or a bookshelf scan holds the pane (was the AddressBar NavigationGuard).",
    },
  },
  state: {
    "kdppublish.manifest": t.object({
      entries: t.array(manifestEntry),
    }),
    "kdppublish.run": t.object({
      running: t.boolean(),
    }),
    "kdppublish.log": t.object({
      lines: t.array(t.string()).describe("The panel log, oldest first, each line stamped [HH:mm:ss]."),
    }),
    "kdppublish.shelf": t.object({
      checked: t.string().describe("When the bookshelf was last read and what changed, for the header."),
    }),
    "kdppublish.limit": t.object({
      banner: t.nullable(t.string().describe("KDP's weekly title-creation limit and when it resets; null when not reached.")),
    }),
    "kdppublish.kdp": t.object({
      url: t.string().describe("The KDP pane's current address."),
      blockedReason: t.nullable(t.string().describe("Why the address bar is locked right now; null when free.")),
    }),
  },
});
