import { useEffect } from "react";
import { host } from "./host";

declare global {
  interface Window {
    /** What AutoWebNav's `awn-observe status kdp` reports for the panel. */
    __awnObserve?: () => {
      running: boolean;
      shelfChecked: string;
      creationLimit: string | null;
      summary: string;
      log: readonly string[];
    };
  }
}

/** The desk's own account of itself for Live Observation, as panel.html's `window.__awnObserve`. */
export function useLiveObservation(): void {
  const running = host.useHostState("kdppublish.run")?.running ?? false;
  const shelfChecked = host.useHostState("kdppublish.shelf")?.checked ?? "";
  const creationLimit = host.useHostState("kdppublish.limit")?.banner ?? null;
  const entries = host.useHostState("kdppublish.manifest")?.entries;
  const log = host.useHostState("kdppublish.log")?.lines;

  useEffect(() => {
    window.__awnObserve = () => {
      const counts = new Map<string, number>();
      for (const { publicationStatus } of entries ?? [])
        counts.set(publicationStatus, (counts.get(publicationStatus) ?? 0) + 1);
      const statuses = [...counts].map(([status, count]) => `${String(count)} ${status}`).join(", ");
      return {
        running,
        shelfChecked,
        creationLimit,
        summary: `${String(entries?.length ?? 0)} tracked · ${statuses}`,
        log: log ?? [],
      };
    };
    return () => {
      delete window.__awnObserve;
    };
  }, [running, shelfChecked, creationLimit, entries, log]);
}
