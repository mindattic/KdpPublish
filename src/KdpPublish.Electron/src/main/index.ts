import { createApp, MAIN_WINDOW_KEY, WindowStateStore } from "@mindattic/electron-main";

async function start(): Promise<void> {
  const desk = await createApp({
    name: "kdppublish",
    title: "KdpPublish",
    bridgeRole: "electron",
    window: { width: 1600, height: 1400 },
    backend: {
      appName: "KdpPublish",
      devPath: "../KdpPublish.UiHost/bin/Debug/net10.0/KdpPublish.UiHost.exe",
    },
    // The KDP pane: its own persistent partition, so the Amazon sign-in lasts. The renderer never opens it in a tour.
    // A new window opens in the pane, and the page's dialogs are answered OK: a run has nobody to click them, and an
    // open one blocks every call into the page.
    browsers: {
      kdp: {
        partition: "persist:kdp",
        url: "https://kdp.amazon.com/en_US/bookshelf",
        popups: "pane",
        dialogs: "accept",
      },
    },
  });
  // The desk opens at the screen's top left, as the WPF window did; once the window has been placed, where it was last.
  if (desk && (desk.launch.info.tour || !new WindowStateStore().get(MAIN_WINDOW_KEY))) desk.mainWindow?.setPosition(0, 0);
}

void start();
