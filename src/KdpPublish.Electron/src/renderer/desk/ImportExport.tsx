import { Button, usePlatform } from "@mindattic/electron-react";
import { useState } from "react";
import { host } from "../host";
import "./ImportExport.css";

/** Reading or writing the whole store can outlast the Bridge's 30 s default. */
const TRANSFER = { timeoutMs: 10 * 60_000 };

/** "20261223-174502", local time: the name the WPF desk gave each export folder. */
function stamp(now: Date): string {
  const two = (n: number) => String(n).padStart(2, "0");
  const date = `${String(now.getFullYear())}${two(now.getMonth() + 1)}${two(now.getDate())}`;
  return `${date}-${two(now.getHours())}${two(now.getMinutes())}${two(now.getSeconds())}`;
}

export interface ImportExportProps {
  /** Both buttons off, as in a tour. */
  readonly disabled?: boolean;
}

/**
 * Import JSON and Export JSON. Each asks for its folder in Main's native dialog, then the host reads or writes it and
 * logs the summary; a cancelled dialog does nothing. A shell without native dialogs uses the host's own folders.
 */
export function ImportExport({ disabled = false }: ImportExportProps) {
  const { dialog } = usePlatform();
  const importJson = host.useHostCall("kdppublish.store.importJson", TRANSFER);
  const exportJson = host.useHostCall("kdppublish.store.exportJson", TRANSFER);
  const [choosing, setChoosing] = useState(false);
  const [dialogError, setDialogError] = useState<string>();
  const busy = choosing || importJson.loading || exportJson.loading;
  const error = dialogError ?? importJson.error?.message ?? exportJson.error?.message;

  /** Runs one dialog; undefined when it was cancelled or could not open. */
  async function choose(open: () => Promise<string | null | undefined>): Promise<string | undefined> {
    importJson.reset();
    exportJson.reset();
    setDialogError(undefined);
    setChoosing(true);
    try {
      return (await open()) ?? undefined;
    } catch (reason) {
      setDialogError(reason instanceof Error ? reason.message : String(reason));
      return undefined;
    } finally {
      setChoosing(false);
    }
  }

  async function onImport(): Promise<void> {
    if (!dialog) {
      await importJson.call({});
      return;
    }
    const fromDir = await choose(
      async () => (await dialog.openFile({ title: "Import KDP JSON from a folder", directory: true }))[0],
    );
    if (fromDir) await importJson.call({ fromDir });
  }

  async function onExport(): Promise<void> {
    if (!dialog) {
      await exportJson.call({});
      return;
    }
    // A save dialog names a folder that does not exist yet, so an export never lands on top of other files.
    const toDir = await choose(() =>
      dialog.saveFile({ title: "Export KDP JSON to a new folder", defaultPath: `kdp-export-${stamp(new Date())}` }),
    );
    if (toDir) await exportJson.call({ toDir });
  }

  return (
    <div className="desk-transfer">
      <Button
        id="btn-import-json"
        size="sm"
        title="Merge a folder of KDP JSON (title-ids.json, category trees, logs) into the KDP store"
        disabled={disabled || (busy && !importJson.loading)}
        busy={importJson.loading}
        onClick={() => void onImport()}
      >
        Import JSON
      </Button>
      <Button
        id="btn-export-json"
        size="sm"
        title="Write the KDP store out as JSON to a new folder"
        disabled={disabled || (busy && !exportJson.loading)}
        busy={exportJson.loading}
        onClick={() => void onExport()}
      >
        Export JSON
      </Button>
      {error && (
        <p className="desk-transfer__error" role="alert">
          {error}
        </p>
      )}
    </div>
  );
}
