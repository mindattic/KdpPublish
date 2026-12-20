import { createApp } from "@mindattic/electron-main";

void createApp({
  name: "kdppublish",
  title: "KdpPublish",
  bridgeRole: "electron",
  window: { width: 1600, height: 1400 },
  backend: {
    appName: "KdpPublish",
    devPath: "../KdpPublish.UiHost/bin/Debug/net10.0/KdpPublish.UiHost.exe",
  },
});
