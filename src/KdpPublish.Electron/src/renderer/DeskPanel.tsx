import { useState } from "react";
import { BookChecklist } from "./desk/BookChecklist";
import { CoverModal } from "./desk/CoverModal";
import { DeskHeader } from "./desk/DeskHeader";
import { ImportExport } from "./desk/ImportExport";
import { LimitBanner } from "./desk/LimitBanner";
import { LiveLog } from "./desk/LiveLog";
import { NotesModal } from "./desk/NotesModal";
import { RunControls } from "./desk/RunControls";
import { useTour } from "./useTour";

/** The control panel's column, as panel.html: header, limit, import and export, the checklist, the run and its log. */
export function DeskPanel() {
  // Off until Main has said this is not a tour, so a tour never has a live button.
  const disabled = useTour() !== false;
  const [notesCode, setNotesCode] = useState<string | null>(null);
  const [coverCode, setCoverCode] = useState<string | null>(null);
  return (
    <section className="desk__panel" aria-label="Control panel">
      <DeskHeader />
      <LimitBanner />
      <div id="main-body" className="desk__body">
        <ImportExport disabled={disabled} />
        <BookChecklist disabled={disabled} onNotes={setNotesCode} onCover={setCoverCode} />
        <RunControls disabled={disabled} />
      </div>
      <LiveLog />
      <NotesModal
        code={notesCode}
        onClose={() => {
          setNotesCode(null);
        }}
      />
      <CoverModal
        code={coverCode}
        onClose={() => {
          setCoverCode(null);
        }}
      />
    </section>
  );
}
