import { useEffect, useState } from "react";
import { host } from "../host";
import { DeskModal } from "./DeskModal";
import "./CoverModal.css";

/** The bytes of a base64 data: URI. The renderer's CSP allows no fetch of data:, so it is decoded here. */
function toBlob(dataUri: string): Blob {
  const comma = dataUri.indexOf(",");
  const type = dataUri.slice("data:".length, comma).replace(/;base64$/, "");
  return new Blob([Uint8Array.from(atob(dataUri.slice(comma + 1)), (char) => char.charCodeAt(0))], { type });
}

type Cover = { readonly url: string } | { readonly message: string };

/** One book's cover; mounted afresh per book, so a reply for an earlier book never shows here. */
function CoverImage({ code }: { readonly code: string }) {
  const { call, error } = host.useHostCall("kdppublish.books.cover");
  const [cover, setCover] = useState<Cover>({ message: "Loading…" });

  useEffect(() => {
    let closed = false;
    let url: string | undefined;
    void call({ code }).then((result) => {
      if (closed || !result) return;
      if (!result.dataUri) {
        setCover({ message: "(no cover.jpg found)" });
        return;
      }
      url = URL.createObjectURL(toBlob(result.dataUri));
      setCover({ url });
    });
    return () => {
      closed = true;
      if (url) URL.revokeObjectURL(url);
    };
  }, [call, code]);

  if (error) {
    return (
      <p className="desk-cover__message" role="alert">
        {error.message}
      </p>
    );
  }
  if ("message" in cover) return <p className="desk-cover__message">{cover.message}</p>;
  return <img className="desk-cover__image" src={cover.url} alt={`Cover of ${code}`} />;
}

export interface CoverModalProps {
  /** The book whose cover shows; null while closed. */
  readonly code: string | null;
  readonly onClose: () => void;
}

/** The cover preview over the desk panel. */
export function CoverModal({ code, onClose }: CoverModalProps) {
  return (
    <DeskModal open={code !== null} onClose={onClose} title={`${code ?? ""} — Cover`}>
      {code !== null && <CoverImage key={code} code={code} />}
    </DeskModal>
  );
}
