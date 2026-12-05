# 2.22.3 — screen controls

Existing uGUI menu, shared by Plex and YouTube. Player rows remain pinned above queue/catalog pagination. Timeline uses the game's overlay-space pointer mapping (same as the DJ desk), previews while dragging and submits one absolute seek on release. Buttons: ±10 s, ±1 min, pause/resume, exact time (m:ss or h:mm:ss); hall volume and next video remain available. Back/forward pagination is separate from playback.

Server `seek_to` binds the absolute position to the displayed item, checks host authority, rejects negative/non-finite times, clamps before the end, preserves pause, and advertises the requested segment to the media worker. Existing relative seek remains compatible.

Validation evidence will be recorded here after the final build. Runtime probe drives the real mouse through the game's input device for timeline and +10 s, then opens/confirms the stock text input and checks decoded playback at the new position; Plex additionally checks pinned controls across catalog pages. Local synthetic video uses the YouTube queue/playback path; Plex uses a real NAS film in the isolated stand, not the live room.

UI references: Unity uGUI RectTransform/Basic Layout documentation; existing QuestConsole and DJ seek controls (no new framework or package).
