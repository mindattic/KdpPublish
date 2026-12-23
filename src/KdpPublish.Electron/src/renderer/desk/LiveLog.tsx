import { FollowTail, useFollowTail } from "@mindattic/electron-react/rich";
import { memo, useRef } from "react";
import { host } from "../host";
import "./LiveLog.css";

const Line = memo(function Line({ text }: { readonly text: string }) {
  return <div className="desk-log__line">{text}</div>;
});

/**
 * The host's log, newest line in view until the user scrolls up. Not the kit's LogView: its rows are one line each
 * with a level, and these are plain stamped text that wraps.
 */
export function LiveLog() {
  const lines = host.useHostState("kdppublish.log")?.lines ?? [];
  const scroller = useRef<HTMLDivElement>(null);
  const tail = useFollowTail(scroller, lines.length);
  return (
    <div className="desk-log">
      <div id="log" ref={scroller} className="desk-log__lines" role="log" aria-label="Log" tabIndex={0}>
        {/* The log only grows at its end, so a line's index is its identity. */}
        {lines.map((line, index) => (
          <Line key={index} text={line} />
        ))}
      </div>
      {!tail.following && <FollowTail newRows={tail.newRows} onJump={tail.jump} />}
    </div>
  );
}
