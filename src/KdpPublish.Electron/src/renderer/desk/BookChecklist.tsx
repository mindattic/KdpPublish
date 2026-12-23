import { Badge, type BadgeKind, Spinner } from "@mindattic/electron-react";
import type { StateOf } from "@mindattic/electron-bridge/contract";
import type contract from "../../../contract";
import { host } from "../host";
import "./BookChecklist.css";

type Book = StateOf<typeof contract, "kdppublish.manifest">["entries"][number];

const COLUMNS = 6;

/** Universes in this order; any other comes after them, by name. */
const UNIVERSE_ORDER = ["glmz", "scry", "source", "epic"];

function universeRank(universe: string): number {
  const index = UNIVERSE_ORDER.indexOf(universe);
  return index === -1 ? UNIVERSE_ORDER.length : index;
}

function groupByUniverse(books: readonly Book[]): [string, Book[]][] {
  const groups = new Map<string, Book[]>();
  for (const book of books) {
    const universe = (book.universe || "other").toLowerCase();
    const group = groups.get(universe);
    if (group) group.push(book);
    else groups.set(universe, [book]);
  }
  return [...groups].sort(([a], [b]) => universeRank(a) - universeRank(b) || a.localeCompare(b));
}

/** The status pill's colour and glyph. */
function statusLook(book: Book): { readonly kind: BadgeKind; readonly glyph: string } {
  switch (book.publicationStatus) {
    case "Publishing":
    case "Waiting (title limit)":
      return { kind: "info", glyph: "⏳ " };
    case "Live (unchecked)":
      return { kind: "warn", glyph: "? " };
  }
  if (book.needsRepublish) return { kind: "warn", glyph: "⟳ " };
  if (book.publicationStatus === "Published") return { kind: "good", glyph: "✓ " };
  if (book.publicationStatus === "WorkInProgress") return { kind: "neutral", glyph: "⚠ " };
  return { kind: "bad", glyph: "" };
}

function statusTip(book: Book): string {
  const liveState = book.kdpLiveState ? ` (${book.kdpLiveState})` : "";
  const shelf = book.kdpStatus ? `On the KDP bookshelf: ${book.kdpStatus}${liveState}` : "Not on the KDP bookshelf.";
  return book.statusNote ? `${shelf}\n${book.statusNote}` : shelf;
}

/** "2026-10-04 04:28 PM", local time. */
function formatPublishedAt(value: string | null): string {
  if (!value) return "—";
  // Every writer stores UTC, but a time read back from the database has no offset, which Date takes as local (KP-T31).
  const date = new Date(/(Z|[+-]\d\d:?\d\d)$/.test(value) ? value : `${value}Z`);
  if (Number.isNaN(date.getTime())) return "—";
  const two = (n: number) => String(n).padStart(2, "0");
  const hours = date.getHours();
  const day = `${String(date.getFullYear())}-${two(date.getMonth() + 1)}-${two(date.getDate())}`;
  return `${day} ${two(hours % 12 || 12)}:${two(date.getMinutes())} ${hours >= 12 ? "PM" : "AM"}`;
}

/** "v5 < v7" only when the published version is behind: a higher one is from an older numbering. */
function versionText(book: Book): string {
  const published = book.localPublishMarker?.version;
  const current = `v${String(book.version)}`;
  return published !== undefined && published < book.version ? `v${String(published)} < ${current}` : current;
}

function publishedTip(book: Book): string | undefined {
  const marker = book.localPublishMarker;
  return marker ? `Last confirmed publish: ${marker.file ?? `v${String(marker.version)}`}` : undefined;
}

interface CheckAction {
  readonly run: () => void;
  readonly pending: boolean;
}

interface CheckCellProps {
  readonly book: Book;
  readonly disabled: boolean;
  readonly signOff: CheckAction;
  readonly hold: CheckAction;
  readonly markUnpublished: CheckAction;
}

/** One of three: held but still live (a warning), confirmed published (a tick), or the sign-off toggle. */
function CheckCell({ book, disabled, signOff, hold, markUnpublished }: CheckCellProps) {
  if (book.heldButLive) {
    const tip =
      "Live on KDP but held. Automated unpublish isn’t built yet — take it down by hand on kdp.amazon.com, then click this to mark it unpublished locally.";
    return (
      <button
        type="button"
        className="desk-books__glyph desk-books__glyph--bad"
        title={tip}
        aria-label={`${book.code}: ${tip}`}
        disabled={disabled || markUnpublished.pending}
        onClick={markUnpublished.run}
      >
        ⚠
      </button>
    );
  }
  // kdpGroundTruthMatchesExpected is false only once this run's pass has visited the book and found it stale.
  if (book.publicationStatus === "Published" && book.kdpGroundTruthMatchesExpected !== false) {
    const tip = book.kdpGroundTruthCheckedAt
      ? "Confirmed live as of this run’s sequential pass."
      : "Published, per the last manifest/bookshelf read.";
    return (
      <span className="desk-books__glyph desk-books__glyph--good" role="img" title={tip} aria-label={tip}>
        ✓
      </span>
    );
  }
  const action = book.readyToPublish ? hold : signOff;
  const tip = book.readyToPublish
    ? "Signed off — included in the next sequential pass. Click to hold it back."
    : "Held back — a pass skips it. Click to sign it off for the next pass.";
  return (
    <button
      type="button"
      className={book.readyToPublish ? "desk-books__glyph desk-books__glyph--good" : "desk-books__glyph"}
      title={tip}
      aria-label={`${book.code}: ${tip}`}
      disabled={disabled || action.pending}
      onClick={action.run}
    >
      {book.readyToPublish ? "●" : "○"}
    </button>
  );
}

interface BookRowProps {
  readonly book: Book;
  readonly disabled: boolean;
  readonly onNotes: (code: string) => void;
  readonly onCover: (code: string) => void;
}

function BookRow({ book, disabled, onNotes, onCover }: BookRowProps) {
  const signOff = host.useHostCall("kdppublish.books.signOff");
  const hold = host.useHostCall("kdppublish.books.hold");
  const markUnpublished = host.useHostCall("kdppublish.books.markUnpublished");
  const calls = [signOff, hold, markUnpublished];
  const error = calls.find((made) => made.error)?.error;

  function action(made: (typeof calls)[number]): CheckAction {
    return {
      pending: made.loading,
      run: () => {
        for (const earlier of calls) earlier.reset();
        void made.call({ codes: [book.code] });
      },
    };
  }

  const { kind, glyph } = statusLook(book);
  return (
    <>
      <tr className="desk-books__row">
        <td className="desk-books__check">
          <CheckCell
            book={book}
            disabled={disabled}
            signOff={action(signOff)}
            hold={action(hold)}
            markUnpublished={action(markUnpublished)}
          />
        </td>
        <td
          className="desk-books__code"
          title={book.readyToPublish ? book.title : `${book.title} — not signed off, will be skipped`}
        >
          {book.code}
        </td>
        <td className="desk-books__icons">
          <button
            type="button"
            id={`notes-${book.code}`}
            className="desk-books__glyph desk-books__glyph--link"
            title="View description.txt"
            aria-label="View description.txt"
            onClick={() => {
              onNotes(book.code);
            }}
          >
            ▤
          </button>
          <button
            type="button"
            id={`cover-${book.code}`}
            className="desk-books__glyph desk-books__glyph--link"
            title="Preview cover.jpg"
            aria-label="Preview cover.jpg"
            onClick={() => {
              onCover(book.code);
            }}
          >
            🖼
          </button>
        </td>
        <td className="desk-books__version" title={publishedTip(book)}>
          {versionText(book)}
        </td>
        <td className="desk-books__status">
          <Badge kind={kind} dot={false} title={statusTip(book)}>
            {glyph + book.publicationStatus}
          </Badge>
        </td>
        <td className="desk-books__published" title={book.kdpPublishedAt ?? undefined}>
          {formatPublishedAt(book.kdpPublishedAt)}
        </td>
      </tr>
      {error && (
        <tr>
          <td className="desk-books__error" colSpan={COLUMNS} role="alert">
            {book.code}: {error.message}
          </td>
        </tr>
      )}
    </>
  );
}

export interface BookChecklistProps {
  /** Sign-off, hold and mark unpublished off, as in a tour. */
  readonly disabled?: boolean;
  /** The row's notes button was clicked. */
  readonly onNotes: (code: string) => void;
  /** The row's cover button was clicked. */
  readonly onCover: (code: string) => void;
}

/** Every tracked book by universe: its sign-off, version, status and last publish. */
export function BookChecklist({ disabled = false, onNotes, onCover }: BookChecklistProps) {
  const manifest = host.useHostState("kdppublish.manifest");
  if (!manifest) {
    return (
      <div id="loading" className="desk-books__loading">
        <Spinner label="Loading the books" />
      </div>
    );
  }
  return (
    <div className="desk-books">
      <table className="desk-books__table">
        <thead>
          <tr>
            <th className="desk-books__check" aria-label="Sign-off" />
            <th>Code</th>
            <th className="desk-books__icons" aria-label="Notes and cover" />
            <th className="desk-books__version">Version</th>
            <th className="desk-books__status">Status</th>
            <th className="desk-books__published">Last Published</th>
          </tr>
        </thead>
        <tbody id="rows">
          {groupByUniverse(manifest.entries).flatMap(([universe, books]) => [
            <tr key={`universe:${universe}`}>
              <th className="desk-books__group" colSpan={COLUMNS} scope="colgroup">
                {universe} ({books.length})
              </th>
            </tr>,
            ...books.map((book) => (
              <BookRow key={book.code} book={book} disabled={disabled} onNotes={onNotes} onCover={onCover} />
            )),
          ])}
        </tbody>
      </table>
    </div>
  );
}
