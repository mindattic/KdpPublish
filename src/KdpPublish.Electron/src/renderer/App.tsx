import { ConnectionBanner } from "@mindattic/electron-shell";
import { DeskPanel } from "./DeskPanel";
import { KdpPane } from "./KdpPane";
import { useLiveObservation } from "./useLiveObservation";

/** The desk: the control panel's fixed column beside the KDP pane, as the WPF window's grid. */
export function App() {
  useLiveObservation();
  return (
    <div className="desk">
      <ConnectionBanner />
      <div className="desk__columns">
        <DeskPanel />
        <KdpPane />
      </div>
    </div>
  );
}
