import { host } from "../host";
import "./LimitBanner.css";

/** KDP's weekly title-creation limit and when it resets, while the host says it is in force; otherwise nothing. */
export function LimitBanner() {
  const limit = host.useHostState("kdppublish.limit");
  if (!limit?.banner) return null;
  return (
    <div id="creation-limit" className="desk-limit" role="status">
      {limit.banner}
    </div>
  );
}
