import { EmptyState } from "@mindattic/electron-react";
import { host } from "../host";

export function HomePage() {
  const manifest = host.useHostState("kdppublish.manifest");
  return (
    <EmptyState
      title="KdpPublish"
      description={manifest ? `${manifest.entries.length.toLocaleString()} tracked` : "Connecting to the backend..."}
    />
  );
}
