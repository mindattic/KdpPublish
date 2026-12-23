import { EmptyState } from "@mindattic/electron-react";
import { host } from "./host";

/** The control panel's column. A placeholder until the checklist, run button and log move over from panel.html. */
export function DeskPanel() {
  const manifest = host.useHostState("kdppublish.manifest");
  return (
    <section className="desk__panel" aria-label="Control panel">
      <EmptyState
        title="KdpPublish"
        description={manifest ? `${manifest.entries.length.toLocaleString()} tracked` : "Connecting to the backend..."}
      />
    </section>
  );
}
