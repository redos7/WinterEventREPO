# Host and DJ console audit

## Reuse / scope

Keep the game's uGUI/TMP pop-up, fonts, buttons, navigation, sliders and overlay renderer. No UI framework or new dependency is needed. This is a BepInEx mod, not an editable Unity project: validate through the existing Wine/real-client stand.

## Findings and changes

- Host navigation only exposed the next page. Added persistent direct tabs (Rooms, Teams, Players, Scores, Lights, Screen); the selected tab is gold. Operator has Cameras and Films tabs. Existing server-side role checks remain authoritative.
- A sentence-sized pop-up constrained long team names and controls. Expanded the panel and row width, separated header/navigation/content/actions, added subtle alternate row backgrounds. Twelve rows and paging remain.
- Rebuilding rows while a mouse is held or a text dialog is above the panel can invalidate controls. Defer refresh until released / active again; expired destructive-action confirmations now return to their normal label.
- The DJ seek control used screen pixels against a UI rendered to an overlay texture. Use `SemiFunc.UIMousePosToUIPos` and the real transformed rectangle, matching the game's overlay mapping. Mouse wheel uses the same mapping. Dragging clamps at both ends.
- The stock `UIGetRectTransformPositionOnScreen` subtracts the *unscaled* pivot offset; the DJ search button is scaled to 0.5. Correct the origin to the transformed lower-left corner, scoped to our DJ/host consoles only. This keeps native hover, click, sounds and gamepad selection.
- Persistent console popups inherited Escape's inactive state after closing a nested text prompt. Their controls were visible but native hover refused them. Give each console its own page-state parent, keeping the separate return-page stack for Back and normal modal interactivity.
- Add local headphone gain on each deck, in addition to the master monitor gain. Persist A/B levels with backward-compatible defaults. Apply only to the local `AudioSource` path, never the outgoing hall mixer.

## Verification

Build: passing. Host full quest real-client regression545PASS,4:05 on final code, including console, rooms, operator and train. Contact-sheet review confirms direct tabs, selected state, row backgrounds and bounded footer. DJ final native-pointer run71PASS,1:59. Search click opens the prompt, filter and return work, cursor seeks B to50%, actual independent slider pointers set A20% / B75%; local B monitor measures0.24 gain and outgoing hall level is unchanged.

Two earlier fixture failures (navigation layer anchored at old origin, exact unprefixed page-title expectation) were corrected and the full host run repeated. DJ visual overlap was removed by eliminating a redundant Mixer heading. Stock scaled-slider local coordinates also used an approximate inverse scale; the scoped patch now uses exact InverseTransformPoint.

The new scoped Harmony patches must be explicitly registered in CabaretPlugin (this mod does not scan all patch classes). The real pointer run caught the missing registration; fixed before release. The subsequent trace isolated the inactive Escape parent and required promoting the persistent popup to its own current menu index as well. Final full DJ and host runs are green after both fixes.

The strengthened DJ probe uses actual Windows cursor movement and legacy mouse down/up paired with Unity InputSystem MouseState (position, delta and buttons) for search and seek (the old check directly invoked `DragSeek`, so it could not detect the coordinate bug). It also checks independent A/B headphone levels and unchanged outgoing audio.


## Handoff

Final UI source through5e36e96 on red/220-ui. Full fixture patch included as ui-probe.patch; merge with the newer roster fixture rather than replace it wholesale. Logs under /Users/server/.openclaw/workspace/tmp/out217/ui220-{host4,dj11}-game.log; summaries and reviewed sheets under /Users/server/.openclaw/workspace/tmp/ui220 (final-dj.jpg, host-pass2.jpg). No production change.

After merging media ScreenConsole, gate Screen footer Next by pages>1 || ScreenConsole.CanControl, and Stop by ScreenConsole.OnScreen && ScreenConsole.CanControl (media owns this API). Operator Films tab and Signature refresh already wired. No new audio synthesis; retained stock UI effects pending parent's Unity AI assets.
