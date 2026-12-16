# Changelog

## 2.29.0 (release candidate, branch red/thunderstore — final number chosen at merge)

- The event server is no longer built into the mod. Set it in `BepInEx/config/winterevent.starlightcabaret.cfg`,
  `[Native server] Host` / `Port` (optionally `Room`, `Display name`), or ship a `StarlightCabaret.server.json` preset
  next to the DLL. The cfg's `Host` wins over the preset.
- With no server set, the main-menu button explains where to set it and makes no connection.
- Wrong host/port values, an unknown host name or a server that does not answer now give a readable message
  (before, a wrong address did nothing visible).
- Settings are re-read on every press of the button: no restart needed after editing the cfg.
- Players updating from 2.28.x keep the server address already saved in their cfg.

## 2.28.3 and earlier

Published on the author's own site; see the repository history: <https://github.com/redos7/WinterEventREPO/commits/main>.
