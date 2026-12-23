import { host } from "../host";
import { useTour } from "../useTour";
import "./DeskHeader.css";

/** How many books are tracked, and when the KDP bookshelf was last read. */
export function DeskHeader() {
  const tour = useTour();
  const manifest = host.useHostState("kdppublish.manifest");
  const shelf = host.useHostState("kdppublish.shelf");
  return (
    <header className="desk-header">
      <div id="counts">{manifest ? manifest.entries.length : "—"} tracked</div>
      <div
        id="shelf-checked"
        className="desk-header__checked"
        title="The KDP bookshelf is re-read every minute while no run is going; status changes and run results are pushed to you (psst)."
      >
        {tour ? "Demo mode: sample books, not connected to KDP" : shelf?.checked}
      </div>
    </header>
  );
}
