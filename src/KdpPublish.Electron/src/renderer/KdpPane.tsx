import { AddressBar, EmbeddedBrowser, EmptyState } from "@mindattic/electron-react";
import { host } from "./host";
import { useTour } from "./useTour";

const BOOKSHELF = "https://kdp.amazon.com/en_US/bookshelf";

/**
 * The live KDP page under its address bar. Main draws the page over this column and keeps it there as the window
 * resizes. The bar is locked while the desk says so. A tour never opens the page, so it never reaches Amazon.
 */
export function KdpPane() {
  const tour = useTour();
  const kdp = host.useHostState("kdppublish.kdp");
  const lockedReason = kdp ? (kdp.blockedReason ?? undefined) : "Connecting to the backend...";

  return (
    <section className="desk__kdp" aria-label="Amazon KDP">
      {tour === false && (
        <EmbeddedBrowser name="kdp" label="KDP page" addressBarId="kdp-address-bar" homeUrl={BOOKSHELF} lockedReason={lockedReason} />
      )}
      {tour && (
        <>
          <AddressBar id="kdp-address-bar" url="" showHome lockedReason={lockedReason} onAction={() => undefined} />
          <EmptyState
            title="Demo mode"
            description="Sample books only. Not connected to Amazon KDP; publishing, sign-off, import and export are disabled."
          />
        </>
      )}
    </section>
  );
}
