/** Options for `mindattic-electron` (build, dev, release); everything left out is the kit's default. */
export default {
  appName: "KdpPublish",
  main: { bundle: [/^@mindattic\//] },
  builder: {
    appId: "com.mindattic.kdppublish",
    icon: "../../assets/kdp.ico",
    config: { productName: "KdpPublish", executableName: "KdpPublish.Electron" },
  },
};
