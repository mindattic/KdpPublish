import { TOUR_SWITCH } from "@mindattic/electron-main";
import { app } from "electron";

/** Switches Chromium, Electron or Node read, alone or as `--switch=value`; they aren't the desk's. */
const RUNTIME_SWITCHES = new Set(["--disable-gpu", "--enable-logging", "--inspect", "--inspect-brk", "--no-sandbox"]);
/** Ones read only as `--switch=value`. Written any other way they are kept, so their value never passes for a book code. */
const RUNTIME_VALUE_SWITCHES = new Set([
  "--force-device-scale-factor",
  "--host-resolver-rules",
  "--lang",
  "--remote-debugging-address",
  "--remote-debugging-port",
  "--user-data-dir",
]);

function isRuntimeSwitch(arg: string): boolean {
  const [name = "", value] = arg.split("=", 2);
  return RUNTIME_SWITCHES.has(name) || (value !== undefined && RUNTIME_VALUE_SWITCHES.has(name));
}

/**
 * The arguments that are the desk's own (Core's LaunchMode), from a whole command line in the order typed. None in a
 * tour, which runs no other mode. A switch this doesn't know is kept: the UiHost refuses it and says so.
 */
export function launchArgs(argv: readonly string[]): readonly string[] {
  if (argv.includes(TOUR_SWITCH)) return [];
  // Unpackaged (`electron [switches] . MXG`), they start after the app's path.
  const first = app.isPackaged ? 1 : argv.findIndex((arg, index) => index > 0 && !arg.startsWith("-")) + 1;
  return argv.slice(first).filter((arg) => !isRuntimeSwitch(arg));
}
