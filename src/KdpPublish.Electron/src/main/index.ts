import { createApp, MAIN_WINDOW_KEY, TOUR_SWITCH, WindowStateStore } from "@mindattic/electron-main";
import { app, dialog } from "electron";
import { chooseDebugPort } from "./debugPort";
import { announceKdpPage, KDP_BROWSER } from "./kdpPage";
import { launchArgs } from "./launchArgs";

// The UiHost drives the KDP page over it. On 127.0.0.1 only, but open for as long as the app runs (docs/ELECTRON-PORT.md);
// a tour has none. Awaited here, at the top level, so that Electron's ready event waits for it.
const remoteDebuggingPort = process.argv.includes(TOUR_SWITCH) ? undefined : await chooseDebugPort();

const ownArgs = launchArgs(process.argv);

/**
 * A second launch only brings this window forward. Its mode isn't run here: the WPF app ran it in a window of its own,
 * and a pass must not start in a desk somebody is using.
 */
function refuseSecondLaunch(argv: readonly string[]): void {
  const args = launchArgs(argv);
  if (args.length === 0) return;
  void dialog.showMessageBox({
    type: "warning",
    title: "KdpPublish",
    message: "KdpPublish is already open.",
    detail: `"${args.join(" ")}" was not started. Close KdpPublish, then start it again.`,
  });
}

async function start(): Promise<void> {
  const desk = await createApp({
    name: "kdppublish",
    title: "KdpPublish",
    bridgeRole: "electron",
    window: { width: 1600, height: 1400 },
    backend: {
      appName: "KdpPublish",
      devPath: "../KdpPublish.UiHost/bin/Debug/net10.0/KdpPublish.UiHost.exe",
      args: ownArgs,
    },
    onSecondInstance: refuseSecondLaunch,
    // The KDP pane: its own persistent partition, so the Amazon sign-in lasts. The renderer never opens it in a tour.
    // A new window opens in the pane, and the page's dialogs are answered OK: a run has nobody to click them, and an
    // open one blocks every call into the page.
    browsers: {
      [KDP_BROWSER]: {
        partition: "persist:kdp",
        url: "https://kdp.amazon.com/en_US/bookshelf",
        popups: "pane",
        dialogs: "accept",
      },
    },
    ...(remoteDebuggingPort === undefined ? {} : { remoteDebuggingPort }),
  });
  if (!desk) return;
  if (desk.backend && !desk.launch.info.tour) announceKdpPage(desk, desk.backend, ownArgs, () => { app.quit(); });
  // The desk opens at the screen's top left, as the WPF window did; once the window has been placed, where it was last.
  if (desk.launch.info.tour || !new WindowStateStore().get(MAIN_WINDOW_KEY)) desk.mainWindow?.setPosition(0, 0);
}

void start();
