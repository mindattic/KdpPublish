import { BridgeClient, BridgeConnection } from "@mindattic/electron-bridge";
import { loopbackEndpoint } from "@mindattic/electron-bridge/main";
import type { BackendSupervisor, MindAtticApp } from "@mindattic/electron-main";
import { app, type WebContents } from "electron";
import { debugPort } from "./debugPort";

/** The pane's name in `createApp({ browsers })`. */
export const KDP_BROWSER = "kdp";
/** The UiHost gives attaching 30 s, after any attaching already going. */
const OPENED_TIMEOUT_MS = 90_000;
const RETRY_MS = 10_000;

const messageOf = (error: unknown): string => (error instanceof Error ? error.message : String(error));

/**
 * Tells the UiHost which page is the KDP pane's, by its DevTools target id, each time one opens and each time a UiHost
 * connects (it may have restarted). The UiHost attaches to that page and no other.
 */
export function announceKdpPage(kit: MindAtticApp, backend: BackendSupervisor): void {
  const log = kit.logger.forCategory("kdp");
  const client = new BridgeClient({
    transport: async () => {
      await backend.refresh();
      return loopbackEndpoint(backend.target)();
    },
    token: backend.token,
    client: "electron-main",
    role: "electron",
  });
  const connection = new BridgeConnection(client, { retryUnauthorizedOnce: true });
  let connected = false;
  let retry: NodeJS.Timeout | undefined;

  const announce = async (): Promise<void> => {
    clearTimeout(retry);
    const page = kit.browsers.get(KDP_BROWSER);
    if (!connected || !page || page.isDestroyed()) return;
    try {
      const port = debugPort();
      await connection.call(
        "kdppublish.kdp.opened",
        { targetId: page.getOrCreateDevToolsTargetId(), ...(port === undefined ? {} : { debugPort: port }) },
        { timeoutMs: OPENED_TIMEOUT_MS },
      );
    } catch (error) {
      log("warn", `The UiHost isn't driving the KDP page: ${messageOf(error)}`);
      clearTimeout(retry);
      retry = setTimeout(() => void announce(), RETRY_MS);
    }
  };

  connection.status.subscribe(({ state }) => {
    connected = state === "open";
    void announce();
  });
  app.on("web-contents-created", (_event, contents: WebContents) => {
    // The kit lists the pane right after its page is made.
    setImmediate(() => {
      if (kit.browsers.get(KDP_BROWSER) === contents) void announce();
    });
  });
  app.on("will-quit", () => {
    clearTimeout(retry);
    connection.stop();
  });
  void connection.start();
}
