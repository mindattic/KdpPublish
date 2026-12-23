import { useState } from "react";
import { BookChecklist } from "./desk/BookChecklist";
import { CoverModal } from "./desk/CoverModal";
import { DeskHeader } from "./desk/DeskHeader";
import { ImportExport } from "./desk/ImportExport";
import { LimitBanner } from "./desk/LimitBanner";
import { LiveLog } from "./desk/LiveLog";
import { RunControls } from "./desk/RunControls";
import { useTour } from "./useTour";

/** The control panel's column, as panel.html: header, limit, import and export, the checklist, the run and its log. */
export function DeskPanel() {
  // Off until Main has said this is not a tour, so a tour never has a live button.
  const disabled = useTour() !== false;
  const [coverCode, setCoverCode] = useState<string | null>(null);
  return (
    <section className="desk__panel" aria-label="Control panel">
      <DeskHeader />
      <LimitBanner />
      <div id="main-body" className="desk__body">
        <ImportExport disabled={disabled} />
        <BookChecklist disabled={disabled} onCover={setCoverCode} />
        <RunControls disabled={disabled} />
      </div>
      <LiveLog />
      <CoverModal
        code={coverCode}
        onClose={() => {
          setCoverCode(null);
        }}
      />
    </section>
  );
}
