# Changelog

## 2.29.2

- Added five synchronized winter encounters with spatial audio, including a flock of bullfinches and a stag-drawn sleigh. Older ambient events occur less often.
- Repaired snow seams and railway terrain. Server operators should use the matching `Server/data/cabaret.json`.

## 2.29.0

- **English interface.** Every menu, the host desk, the 22 quest rooms (boards, hints, results), signs, prompts and
  messages are now in English and Russian. `[Interface] Language = auto|en|ru` (auto follows the game's language).
  Rooms play the same in both languages: for example, the Safe's serial shows Latin letters in English and the rules
  name the same letters.
- **Room passwords.** If a room has a password, the mod asks for it in a small window (masked, with Show and an optional
  Remember). A wrong password can be retried straight away. Open rooms work as before.
- Licence: MIT. The package now includes `LICENSE`, `THIRD_PARTY_NOTICES.md` and `ASSETS.md` (asset provenance and AI
  disclosure).

- The event server is no longer built into the mod. Set it in `BepInEx/config/winterevent.starlightcabaret.cfg`,
  `[Native server] Host` / `Port` (optionally `Room`, `Display name`), or ship a `StarlightCabaret.server.json` preset
  next to the DLL. The cfg's `Host` wins over the preset.
- With no server set, the main-menu button explains where to set it and makes no connection.
- Wrong host/port values, an unknown host name or a server that does not answer now give a readable message
  (before, a wrong address did nothing visible).
- Settings are re-read on every press of the button: no restart needed after editing the cfg.
- Players updating from 2.28.x keep the server address already saved in their cfg.

**What to do.** Downloaded from the author's site (download.site.test): nothing; the download already points at the
author's server. From Thunderstore: set `[Native server] Host` (and `Port`) to the server you play on, or put the
`StarlightCabaret.server.json` your server's host gives you next to the DLL. To pick a language: `[Interface] Language`.

**Known issues / not verified.**
- Firecracker packaging labels stay Russian (decoration). Team, room, player names and track titles show as typed.
- After switching the language, signs and boards change on the next visit; drink, wire and costume names after a game restart.
- People in one room can use different languages, but they need a shared language to talk: in the Safe a Russian reader
  sees «Р» where an English reader sees «R» (same letter, same solution).
- Room passwords need a server with password support; an older server simply has no password rooms. Players still on
  2.28.x cannot enter a password room (they get an «update the mod» message); open rooms work for everyone.
- English text was checked in the game for the menus, host desk, the quest rooms and the password window; the shop menu,
  train/route prompts, wardrobe, scores, lights and screen pages were translated but not all seen in English in a game.
  Not yet played through in a game: the Safe in English and a room with players in both languages.

### По-русски

- **Английский язык.** Всё меню, пульт ведущего, 22 квест-комнаты, вывески и подсказки теперь есть на английском и
  русском. Язык выбирается сам по языку игры; вручную — `[Interface] Language = auto|en|ru` в
  `BepInEx/config/winterevent.starlightcabaret.cfg`. Меню меняется при следующем открытии, вывески — при следующем входе,
  названия напитков и костюмов — после перезапуска игры.
- **Адрес сервера — в настройках.** Мод с сайта download.site.test уже настроен на наш сервер, делать ничего не нужно.
  Сохранённый в cfg адрес после обновления остаётся. Мод с Thunderstore сервера не знает: впишите `[Native server] Host`.
- **Комнаты с паролем.** Если у комнаты есть пароль, мод спросит его в маленьком окне; неверный можно ввести заново.
  Открытые комнаты — как раньше. На 2.28.x в комнату с паролем войти нельзя: обновите мод.
- **Лицензия MIT**, в архиве `LICENSE`, `THIRD_PARTY_NOTICES.md` и `ASSETS.md`.
- Известное: надписи на упаковке петард остаются русскими; имена команд, комнат и игроков — как их ввели.

## 2.28.3 and earlier

Published on the author's own site; see the repository history: <https://github.com/redos7/WinterEventREPO/commits/main>.
