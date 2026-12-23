# Stage roles — 2.7.0

Existing Rust/Rapier authority + Photon/Luxon + Photon Voice are retained.
No new identity provider, UGS service, video service or extra paid backend.
The trusted-LAN, same-origin/CSRF-protected admin panel sends a private IPC `role` command for an
active actor; the public client action allowlist cannot assign a role.
Assignments belong to the current connection, not a claimed nickname/Steam ID.

- guest: no stage powers.
- dj: F enters the physically clear booth on the audience's left, F returns.
  PA eligibility also checks current distance to the booth.
- operator: F toggles visual invisibility, Q toggles authoritative bounded
  collision-free flight; Space/Ctrl ascends/descends. Turning flight off returns
  to the saved safe position (or a clear arrival). R acquires/releases a single
  shared projector. Removing role/disconnect releases it.
- host: F takes the exclusive microphone within reach or returns it to its dock.
  Host speech near the dock or while holding it is routed through hall speakers;
  the avatar's original spatial source is reduced to 35% while amplified.

- jury: no stage powers. Plays rooms, hunts and games like a guest (`StageRole::plays`)
  and marks each karaoke song from 1 to 10.

## The karaoke jury

While the vote is open a juror sends `{"op":"judge","run":N,"mark":1..10}`; a second mark
replaces the first. Refusals: `invalid_mark`, `jury_required`, `vote_closed`, `own_song`.
A juror's `vote` is refused with `jury_marks`: jurors give marks, everybody else gives stars.

- With at least one mark, the jury's average replaces the stars in the total, mixed with the
  notes by the host's weight. The audience's stars are still collected and shown.
- With no marks (no jury, or a jury that stayed silent) the stars count as before.
- A juror who sings does not mark their own song.
- The vote still closes early once everybody has voted, but not within 2 s of a mark, so a
  gamepad can step to the one meant.
- During the vote the snapshot has only `run.marked`, the actors who have marked. The marks
  come with the result: `result.jury` (`actor`, `name`, `mark`) and `result.mark`, the average
  times 100. Both are left out when nobody marked.
- The result then stays up 5 s longer, while clients show the marks one by one before the total.
- The singer's points are booked as soon as the vote closes, but the snapshot leaves them out until
  the last mark has been shown (`karaoke_hold_ticks`): the score, the evening's results, and the
  ledger from that line on.
- The host's desk names the jurors still to mark.
- Leaving, or joining or leaving the jury during the vote, takes that player's vote or mark back.
- With the host's «Голосование» switched off there is no vote at all, for the jury either.

The host desk's «Фейерверк» button sends `{"action":"quest","command":{"do":"fireworks","seconds":16}}`.
Only a current host can launch the show. The duration is an integer from 8 to 60 seconds and defaults
to 16 when omitted. An out-of-range value returns `fireworks_duration`. A second launch during the
show returns `fireworks_running` and leaves the current timing intact.

The world publishes `stage_roles.fireworks_seconds` and the end tick `stage_roles.fireworks_until`
(zero before the first show). Clients use the room clock to play the same sequence, including guests
joining halfway through. The slider sets the next launch. Older worlds with just the end tick get
the original 16-second command without a duration. Worlds without either key hide the button.
The cue expires without changing quest progress and does not survive a server restart.

The projector renders the shared scene from the operator's replicated position,
yaw and pitch; it is not compressed video/screen sharing. No UI is captured.
Camera rendering is capped at 20 Hz to a shared 1280×720 texture; the screen itself
is excluded during its own capture. Curtains animate from canonical ownership.

New assets were generated through the owner's authorized Tripo Chrome session.
Task IDs are in Tripo/StageRoles/tasks.json. Raw GLBs remain private; runtime
models are mesh-seam-aware decimated and atlas textures resized to 1024 pixels.
`Authoring/prepare_stage_props.py` is the repeatable optimization script.

Verification (2026-12-02):

- 36 Rust tests pass, including admin-only roles, exclusive broadcast/microphone,
  stale/invalid flight input, flight bounds, revocation, and late join.
- 21 actual Direct3D11 role checks pass with independent SDK peers: grant/revoke,
  flight and invisibility, DJ teleport, exclusive screen and remote camera pose/FOV,
  microphone carry/cable, and both PA outputs contain decoded voice samples.
- PA revocation silences speakers; DJ desk speech activates them. Test audio is
  deterministic Opus, not the owner's live microphone. Feed it at its true 50 Hz:
  once-per-render-frame starves playback when the test renderer runs at ~9 FPS.
- Admin HTTP role round trips and CSRF rejection pass. Browser-rendered admin UI
  was not verified; the attached browser rejected localhost navigation.
- Flight trace has no backwards body/camera steps during ascent at ~9 rendered
  FPS. Normal desktop 60/144 FPS visual smoothness remains unverified.
- Inspected rendered desk, microphone/cable, opening/closing curtains and the
  projector picture. Its dedicated camera preserves the animated night sky.

Deployment preserves the collision map and saved progression. Never restart an
occupied production room. Assignments are connection-scoped, not persistent
nickname-based privileges. The operator stream is scene reconstruction, not video.
