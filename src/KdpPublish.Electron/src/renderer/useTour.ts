import type { MindatticApi } from "@mindattic/electron-bridge/preload";
import { useEffect, useState } from "react";

/** Whether the app runs as a tour (`--tour`); undefined until Main has answered. */
export function useTour(): boolean | undefined {
  const [tour, setTour] = useState<boolean>();
  useEffect(() => {
    void (window as { mindattic?: MindatticApi }).mindattic?.desktop.launchInfo().then((info) => { setTour(info.tour); });
  }, []);
  return tour;
}
