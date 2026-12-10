# 2.24.0 — physics recheck: jump, snow, results with the motion; host/operator desks

## Что изменилось для игроков

Эталон — физика оригинальной игры: как предмет или прыжок выглядит у того, кто действует.

**Прыжок: больше не откатывает назад.** Раньше картинку в прыжке поправляло задним числом (сервер считал нажатие на 1–2 кадра позже, а приземление проваливалось в пол на 8,6 см). Худшая поправка за прыжок была 58 см при 0 мс пинга, 71 см при 60 мс, 104 см при 120 мс (+2 % потерь); теперь 1,2 см во всех трёх случаях, в среднем 0,1 см. Финальная сборка: вертикальная поправка ≤ 0,6 см, горизонтальная ≤ 1,2 см (прыжок с бега), высота прыжка 1,47 м — как в оригинале.

**Снежки разбиваются при ударе.** У бросившего снежок разлетается в момент удара: от касания до разлёта было 102 / 170 / 223 мс (0 / 60 / 120 мс пинга), стало 22–52 мс (1–2 кадра), без проскальзывания мимо места удара на 1–3,6 м. У зрителей разлёт приходит раньше: медиана/p90 было 124/214 мс при 60 мс пинга и 163/275 мс при 120 мс, стало 74/114 и 93/169 мс.

**Ком, поставленный на другой ком, прилипает сразу.** Раньше он мог упасть и «телепортироваться» обратно (падение 103 см, рывок назад 81 см); теперь 0 см, 21 из 21 постановок прилипли. Снеговик «одевается» раньше: было 318–397 / 416–518 / 486–529 мс после того, как голову поставили на место, стало ~70–120 / 154–195 / 211–304 мс.

**Остальные физические результаты приходят вместе с движением.** Разбитые предметы, снеговики, напитки, предметы праздничной лавки, падения игроков больше не ждут 200-мс паузы в рассылке состояния: у зрителя результат приходит одновременно с позой предмета того же тика (было до +148 мс p90 при 60 мс пинга). Пролитый стакан при 120 мс: p90 315 → 145 мс.

**Пульты ведущего и оператора (2.24):**
- раздача на команды заранее говорит, если не выйдет («Раздать 42 гостей по 4 → 11 команд · больше 8, не выйдет»); свободная комната говорит до нажатия «Старт», если команда не войдёт;
- строки больше не перестраиваются каждую секунду — нажатия не теряются (было 5 промахов из 48 нажатий, стало 0 из 58);
- золотая строка состояния под вкладками на каждой странице (комнаты, охота, экран, свет; у оператора — «ВЫ В ЭФИРЕ», слежение, полёт, невидимость);
- «Найти…» на Игроках и Камерах, сортировка: персонал → команда → имя; команда и комната показываются по имени;
- листание колесом и PgUp/PgDn, вкладки клавишами 1–7; пульт открывается на последней вкладке и странице;
- одинаковый порядок кнопок внизу; «Сброс вечера» с понятным подтверждением; «Старт: команда»;
- фильмы: поиск по названию (буфер — «Из буфера»), «−10/+10» страниц, «всего N»; «Показать первое» только когда есть что показать;
- оператор: заголовок «ОПЕРАТОР · Камеры · N в зале», строка подсказок с клавишами и причиной отказа; ведущий: «[F] взять микрофон» / «микрофон у вас · [F] вернуть».

**Совместимость.** Полный эффект — с миром 2.24.0 и новым адаптером (они нужны для прыжка без поправок и результатов «с движением»). Клиенты 2.23.2 продолжают работать с новым сервером, а клиент 2.24.0 — со старым сервером 2.23.0 (с прежней точностью).

## Verification evidence

Candidate source: bc71973 (version 2.24.0). Commits after it change no DLL source: release notes, `Mod/manifest.json` 2.23.2 → 2.24.0 and the player README (`git diff bc71973 HEAD --stat -- Mod Server` lists only `Mod/README.md` and `Mod/manifest.json`, neither compiled into the DLL). Tested DLL SHA-256 `087d193174a37e1c457bd21bfdc53ada5f8f1e083ed0e9f2736ffc181f300830` (stamped 2.24.0+bc71973). `ci/plugin/StarlightCabaret.dll` was built with HEAD set back to bc71973 (the build stamps HEAD), so the shipped DLL is these exact tested bytes.
Binaries tested: world `red-native-world` 2.24.0 SHA-256 `f8551c9116c08eb8f7c0d3b5e8f2efa685a6dea28227d8871c039e51d6180f28` (code of 23a9963, rebuilt from HEAD byte-identically); adapter SHA-256 `00e631d5265b66a7da8a27b0d88c4d1cc8c7c906fd42ab8e479ee855985c2802` (luxon red/224-snow da7a1cc); map `Server/data/cabaret.json` SHA-256 `878cc02221a117739975b4e1c5782f69378c488be707405a64dba4b2dc026c64` = the live map (unchanged). Probes: luxon red/224-probes 7f80238.

- Rust: 304 passed, 0 failed, 4 ignored.
- Bridge resilience (motor 3 SDK peer, new world + adapter): RESULT 12/13 (×2). The one failure, «broadcast ownership is replicated» (an SDK peer's raw `role_broadcast`), fails identically on the live production world 2.23.0 + live adapter and on the new world + live adapter; the same path works in game on this build (quests: the operator's picture is on the stage screen, the desk shows «В ЭФИРЕ»). Stale probe, not a product change. The 12 other checks pass, including a jump followed by another input in the same tick (rise 1.47 m) and one jump from a flag repeated in three packets.

### In-game regression (new DLL + world 2.24.0 + adapter 00e631d5)

| scenario | result |
|---|---|
| quests (full host console, rooms, operator camera, train) | PASS |
| roles | PASS |
| props --props-shipped (grab/throw/store) | PASS |
| props at 120 ms RTT + 2 % loss | PASS |
| festive shop (world-level purchase/grab/store/foreign-take refusal) | PASS |
| snow | PASS |
| snowlag 0 ms / 120 ms (+2 % loss) | PASS / PASS |
| throw, throwcup, tumble | PASS |
| social (drinks) | PASS |
| lights | PASS |
| DJ desk | PASS |
| YouTube screen controls (Release/2223 checks) | PASS |
| UI audit: ConsoleAudit, 43 people, host + operator | PASS |
| Plex: real film, timeline drag to 1 h, exact hour, pause kept | PASS |
| join with 58 crowd peers (60 in the room) | client in at 84–112 fps, all 58 peers stay connected, 59 remote players shown; probe check FAIL only because it expects exactly one remote guest |
| throws: 2.24 vs 2.23.2 on the server (held 1 s / tap / 2 kg crate) | equal: 13.86 m/s +11°, 11.8 m / 4.3–4.5 m/s / 3.32 m/s on both |

### Compatibility matrix

| client | server | result |
|---|---|---|
| 2.24.0 | world 2.24.0 + new adapter | full regression above |
| 2.23.2 (public DLL d0fafff4) | world 2.24.0 + new adapter | props, snow, snowbreak ×2, snowlag 120 ms PASS; walk/jump captured; quests: 383 checks pass, stops at a 2.24-only desk layout check (probe expects the 2.24 search row) |
| 2.24.0 | live world 2.23.0 + live adapter a3fe113b | props, snow, quests (full + train) PASS; jump falls back to the old accuracy |

### Measurements (stand, final binaries)

- Own jump, picture correction (9 jumps: standing, walking, running, back, hops, buffered, sprint): before worst 58 / 71 / 104 cm at 0 / 60 / 120 ms (+2 % loss); final worst vertical 0.6 / 0.5 / 0.5 cm, horizontal ≤1.2 cm, ground ≤0.4 cm, peak 1.47 m (stock 1.47).
- Snowball burst, thrower: landing → burst 102 / 170 / 223 ms → 22–52 ms. Spectator puff median/p90 at 60 ms 124/214 → 74/114, at 120 ms 163/275 → 93/169.
- Lump set on another: fall 103 cm + snap 81 cm → 0 cm; 21/21 stuck. Snowman dressed after the head is set back: 318–397 / 416–518 / 486–529 ms → 81–118 ms at 0 ms, 211–223 ms at 120 ms (final build).
- Physical results vs the pose of the same tick (spectator): p90 +148 ms at 60 ms → −1 ms (arrive together). Results reach client/spectator median at 120 ms: 106/94 ms (2.23.2 client 120/104).
- Spectator delay of a moving player (world body behind the player's own simulation, median): 2.23.2 18.7 / 37.6 / 64.1 ms; 2.24.0 17.5 / 40.7 / 83.5 ms at 0 / 60 / 120 ms (+2 % loss; 65.8 ms at 0 % loss). The jitter buffer costs spectators up to ~20 ms at 120 ms with loss.
- Upstream: bytes per packet unchanged (~171 B); packets follow the client frame rate, each carries up to 48 unacknowledged ticks. No bandwidth change is claimed.
- Adapter guard: urgent physical results capped at 6000 B/s per receiver (12000 B burst), otherwise the 200 ms cadence.

### Known probe-only failures (not product defects)

- snowbreak «the middle thrown at the ice did not break»: the throw leaves at 9.43 m/s on both 2.23.2 and 2.24; the 2.24 client stops 0.2–0.5 m further on the probe's scripted walk (stock-like braking), so the probe releases the lump 6–8 cm lower and it hits the ice at a glance. On 2.23.2 the same throw passes the hard-surface rule by 0.5 % (4.34 vs 4.32 m/s). Ice breaks work on this build (4 of 7 hard throws in snowlag broke, burst 32–34 ms after the drawn impact).
- snow with the latency spectator (RED_PHYSLAG) «dragged 8.9 m…»: the extra listening peer lands in the drag line and pins the lump; without it snow PASS.
- stall «the page has not six cards»: the probe looks for «Drink 1..6» cards, removed with the 2.23 festive shop. The 2.23.2 DLL fails it the same way.
- Shared YouTube/Plex screen probe: its SDK guests say motor 2 and are dropped as outdated (since 2.20); the Release/2223 screen checks (motor 3) pass.
- roles with 58 crowd peers: the role probe's own SDK peer is the 61st member of a 60-seat room.
- 2.23.2 client quests: stops at a 2.24-only desk layout check (search row), after 383 passing checks.

### Not verified

- Buying in the festive shop in game (no in-game purchase probe; world-level purchase/grab/store checks pass) and the stall page (stale probe).
- Physical events under a full 60-person room (the crowd bots cannot walk in the harness; bytes measured only when idle).
- 20 fps with 120 ms RTT: a late tick can still cost one tick of correction (≤19–25 cm, rare).
- Stock residual slide after landing (~0.2 s) and native prop impact sounds (stock impact effects are off for native props) — unchanged.
- UI at 1440p/720p (the Wine window stays 1920×1080; the menu is a fixed overlay scaled to the screen).


## Production verification (10 December 2026)

- Published: main `58457e3`, CI run 48498734780; the public `StarlightCabaret-2.24.0.zip` carries the tested DLL `087d1931…f300830` byte for byte.
- Deployed with no humans and no connections in the room: world `f8551c91…`, adapter `00e631d5…` (luxon `red/224-snow` `da7a1cc`), map unchanged, evening progress unchanged, backup `main-2240-20261210T095116`.
- Live smoke on the public endpoint in its own temporary room (removed afterwards): 10 of 10 checks; the public room stayed open and empty.
