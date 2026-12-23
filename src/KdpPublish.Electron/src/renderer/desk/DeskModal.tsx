import { Modal, type ModalProps } from "@mindattic/electron-react";
import type { ReactNode } from "react";
import "./DeskModal.css";

/** Puts panel.html's ids, which the tour clicks, on the kit modal's parts. */
function tagParts(dialog: HTMLDivElement | null): void {
  dialog?.parentElement?.setAttribute("id", "modal-backdrop");
  dialog?.querySelector(".ma-modal__close")?.setAttribute("id", "modal-close");
}

export interface DeskModalProps {
  readonly open: boolean;
  readonly onClose: NonNullable<ModalProps["onClose"]>;
  readonly title: string;
  readonly children: ReactNode;
}

/** A modal over the desk panel, as panel.html's one: Esc, the backdrop and the close button close it. */
export function DeskModal({ open, onClose, title, children }: DeskModalProps) {
  return (
    <Modal
      open={open}
      onClose={onClose}
      ref={tagParts}
      className="desk-modal"
      title={<span id="modal-title">{title}</span>}
    >
      <div id="modal-body">{children}</div>
    </Modal>
  );
}
