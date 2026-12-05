# 2.22.3 — screen controls

Existing uGUI menu, shared by Plex and YouTube. Player rows remain pinned above queue/catalog pagination. Timeline uses the game's overlay-space pointer mapping (same as the DJ desk), previews while dragging and submits one absolute seek on release. Buttons: ±10 s, ±1 min, pause/resume, exact time (m:ss or h:mm:ss); hall volume and next video remain available. Back/forward pagination is separate from playback.

Server `seek_to` binds the absolute position to the displayed item, checks host authority, rejects negative/non-finite times, clamps before the end, preserves pause, and advertises the requested segment to the media worker. Existing relative seek remains compatible.

Validation evidence will be recorded here after the final build. Runtime probe drives the real mouse through the game's input device for timeline and +10 s, then opens/confirms the stock text input and checks decoded playback at the new position; Plex additionally checks pinned controls across catalog pages. Local synthetic video uses the YouTube queue/playback path; Plex uses a real NAS film in the isolated stand, not the live room.

UI references: Unity uGUI RectTransform/Basic Layout documentation; existing QuestConsole and DJ seek controls (no new framework or package).

Probe preflight: the default adapter build was older than production; all final runs pin a copy of the installed adapter (SHA a3fe113ba5cef84554bbed340e2db7f05e4b2fdd1062a028db48b22978befbaf). Scratch SDK guests negotiate motor 3, and scripted input hooks Transmit. Existing wardrobe/roster probes were adapted to the already-shipped 61-unit portraits and separately labelled roster wrapper (stock slider is a child; role/gain text has its own label). Assertions still check the visible labels, host tools, replicated gain and layout. No wardrobe/roster production code was changed for this release. The first short-video +10-second assertion was corrected to start sufficiently before the end instead of ignoring the server's end clamp.

## Final candidate results

- Source candidate 65ae242; tested/package DLL SHA-256 `7674aa8230599495dd05fde3a9fe3191932a732bfee74cb6770562ce50bcd564`.
- Rust: 287 passed, 4 ignored. Includes item-bound, host-only hour seek, paused seek, end clamp and stale-item rejection.
- Game: 5/5 final scenarios passed (YouTube-path synthetic clip controls; real Plex film at one hour; roles; props; full host/quest/train sequence). See verified/latest-results.json; failed stale-probe attempts remain in results.jsonl.
- Bridge resilience: 13/13. Adapter unchanged. Package manifest and DLL hash verified.
- Visual reviews: removed unsupported pause glyphs; kept transport separate from browsing, made Next independent of pagination, removed the redundant bottom Next while a video plays. Final Plex page-two capture confirms the player stays visible, poster rows and buttons do not collide.
- The previously documented 2.22.1 motion-yaw sampling issue is not changed or claimed fixed by this scoped UI release.

## Production verification

Published via successful Actions run 47558841281 (artifact 15948069985); downloaded public ZIP SHA-256 `3e932e95b13e5f9948c967d05bdce722bfb0e3059dfe7f9f570b46aa0550c5de`, embedded DLL matches the final tested hash above. Guarded deploy ran at zero connections, preserved progression and map identity, and kept the existing adapter. Backup: screen-controls-2223-20261205T212054.

Public Photon smoke: 10/10 checks passed, including host-only Plex show, absolute 1-hour seek, preserved pause, relative −1-minute seek and stop. The separate test room was removed; the original room was not used for playback tests. The smoke probe now merges event189 player-field patches as well as root `set`; its first attempt timed out observing the already-granted role because it only merged root fields. This was a probe fix, not a client/server change.
