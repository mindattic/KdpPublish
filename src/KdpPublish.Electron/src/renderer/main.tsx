import "@mindattic/electron-react/styles.css";
import "@mindattic/electron-shell/styles.css";
import "./desk.css";
import { createBridge } from "@mindattic/electron-react";
import { defineApp, restoreTheme, ShellRoot } from "@mindattic/electron-shell";
import { createRoot } from "react-dom/client";
import contract from "../../contract";
import { App } from "./App";

const app = defineApp({ name: "KdpPublish" });

const root = document.querySelector("#root");
if (!root) throw new Error("KdpPublish: #root is missing from index.html.");

restoreTheme("light");
/** The kit's providers around the one desk view: no sidebar or page routing, as the WPF window had none. */
createRoot(root).render(
  <ShellRoot app={app} bridge={createBridge({ role: "electron" })} contract={contract} defaultTheme="light">
    <App />
  </ShellRoot>,
);
