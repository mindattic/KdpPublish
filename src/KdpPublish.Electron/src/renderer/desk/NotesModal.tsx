import { host } from "../host";
import { DeskModal } from "./DeskModal";
import "./NotesModal.css";

export interface NotesModalProps {
  /** The book whose description.txt shows; null while closed. */
  readonly code: string | null;
  readonly onClose: () => void;
}

/** One book's description.txt, as the manifest carries it. */
export function NotesModal({ code, onClose }: NotesModalProps) {
  const manifest = host.useHostState("kdppublish.manifest");
  const description = manifest?.entries.find((book) => book.code === code)?.description;
  return (
    <DeskModal open={code !== null} onClose={onClose} title={`${code ?? ""} — Description`}>
      <pre className="desk-notes__text">{description?.trim() ? description : "(no description.txt found)"}</pre>
    </DeskModal>
  );
}
