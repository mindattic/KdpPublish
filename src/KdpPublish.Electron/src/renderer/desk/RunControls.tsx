import { Button } from "@mindattic/electron-react";
import { host } from "../host";
import "./RunControls.css";

export interface RunControlsProps {
  /** The run button off, as in a tour. */
  readonly disabled?: boolean;
}

/** Starts the sequential pass over the whole roster. When the host can't start one, the log says why. */
export function RunControls({ disabled = false }: RunControlsProps) {
  const manifest = host.useHostState("kdppublish.manifest");
  const running = host.useHostState("kdppublish.run")?.running ?? false;
  const { call, error, loading } = host.useHostCall("kdppublish.run.start");
  return (
    <div className="desk-run">
      <Button
        id="btn-start"
        variant="primary"
        disabled={disabled || running || !manifest?.entries.length}
        busy={loading}
        onClick={() => void call({})}
      >
        {running ? "Running…" : "▶ Run Sequential Pass"}
      </Button>
      {error && (
        <p className="desk-run__error" role="alert">
          {error.message}
        </p>
      )}
    </div>
  );
}
