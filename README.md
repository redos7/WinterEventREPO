# Starlight Cabaret · Winter Event for R.E.P.O.

Зимний ивент для R.E.P.O.: мод **Starlight Cabaret** (клиент BepInEx) и собственный сервер мира, на котором до 60 игроков
собираются в зимнем поместье — кабаре со сценой, квест-комнаты, поезд, каток, лавка, кино на экране зала, диджей, караоке.

*A winter event for R.E.P.O.: the **Starlight Cabaret** mod (BepInEx client) and its own world server for up to 60 players —
an estate with a cabaret stage, quest rooms, a train, a rink, a shop, films on the hall screen, a DJ and karaoke. English
summary at the end.*

https://github.com/user-attachments/assets/aeaeffd8-0600-4ff9-9601-787a0abe5bc3

[Видео по-русски](docs/DEMO.md#по-русски) · [About the video](docs/DEMO.md)

---

## Игрокам: установка

**Самый простой путь — сайт:** https://download.site.test/mods/winterevent/
- кнопка **«Установить»** скачивает установщик: он сам ставит BepInEx и мод в r2modman и перезапускает его;
- или скачайте **StarlightCabaret-<версия>.zip** и импортируйте его в r2modman / Thunderstore Mod Manager
  (Settings → Import local mod);
- вручную: распакуйте архив и скопируйте **всё** из папки `plugins/` (DLL и `StarlightCabaret.server.json`) в
  `BepInEx/plugins/` вашего профиля. Нужен BepInExPack 5.4.2305.

**Вход:** в главном меню игры — кнопка **«Сервер событий»** по центру: мод сам подключается и входит в зал (первая открытая комната со свободными местами). Адрес сервера уже
прописан в `StarlightCabaret.server.json`; поменять его можно в конфиге BepInEx `winterevent.starlightcabaret.cfg`,
раздел `[Native server]` (Host / Port / Room).

**Версии:** у всех игроков и у сервера должна быть одна версия. Что изменилось и нужно ли обновляться — в
[`Mod/README.md`](Mod/README.md) (описание каждой версии на русском и английском) и [`Mod/CHANGELOG.md`](Mod/CHANGELOG.md).

**Язык:** интерфейс на русском и английском, по языку игры. Переключить вручную: конфиг, `[Interface] Language`.

## Ведущим и диджеям

- **Ведущий** — Esc → «Ведущий»: вечер и команды, люди (счёт, пинг, кик, «тише в зале», замок сцены), сцена и экран
  (YouTube, VK, фильмы), очки, лавка, превью квест-комнат с кнопкой «Туда», караоке.
- **Диджей** — пульт за диджейской стойкой: две деки, очередь, микрофон, свет (кнопка «Свет: …» рядом с «Назад», клавиша L).
- **Караоке** — список песен (ссылки YouTube/VK, по желанию файл нот UltraStar), гости записываются через Esc → «Караоке»,
  оценка: голосование зала и ноты. Подробно — в разделе 2.30.1 файла `Mod/README.md`.

## Свой сервер

Всё, что нужно серверу, — в этом репозитории. Пошаговая инструкция: **[`docs/HOSTING.md`](docs/HOSTING.md)**
(кратко по-русски: [`docs/HOSTING.ru.md`](docs/HOSTING.ru.md)), состав — [`ServerHost/README.md`](ServerHost/README.md).
Коротко: одна машина с публичным адресом, Ubuntu 24.04 x86_64, `ServerHost/build-linux.sh` собирает мир (Rust) и адаптер
(C++), ставит службы systemd и панель управления. Игра на сервере не нужна.

Заодно он поднимает веб-сервер (Caddy): на `https://<ваш домен или IP>/` — красивая страница о моде и вашем сервере (кто
сейчас играет, идёт ли вечер, как подключиться), кнопка «Войти» ведёт в панель за паролем. Пароль администратора
придумывает установщик и показывает один раз; с `--domain` сертификат настоящий, без домена — самоподписанный на IP.
Подробно: раздел 7a в `docs/HOSTING.md`.

## Что где лежит

| Папка | Что |
|---|---|
| `Mod/` | клиентский мод: C# (BepInEx 5, netstandard2.1), строки RU/EN (`Mod/Lang/`), модели, шейдеры, звуки |
| `Server/` | мир сервера на Rust (физика PhysX, 50 тиков/с), карта `Server/data/cabaret.json`, тесты; `Server/tools/screen/` — загрузчик видео для экрана зала |
| `ServerHost/` | всё для хостинга: исходники адаптера, панель, службы systemd, примеры конфигов |
| `ci/` | упаковка мода (`package.py`), проверка переводов (`loc.py`), готовая DLL релиза (`ci/plugin/`) |
| `Authoring/`, `Map/`, `Tripo/`, `Audio/`, `References/` | исходники ассетов и инструменты для их сборки |
| `docs/` | хостинг |

## Разработчикам: сборка

**Мод (DLL).** Нужны .NET SDK 8 и установленная игра с BepInEx — сборка ссылается на сборки игры:

```sh
export GameManaged="<путь к игре>/REPO_Data/Managed"
export BepInExCore="<профиль r2modman>/BepInEx/core"
dotnet build Mod/StarlightCabaret.csproj -c Release
```

**Мир сервера.**

```sh
cd Server
cargo test --release      # весь набор тестов
cargo build --release     # target/release/red-native-world
```

**Переводы.** Каждая строка интерфейса идёт через `L.T(...)` и должна иметь русский и английский вариант:
`python3 ci/loc.py check` должен давать 0 проблем.

**Пакеты.** `python3 ci/package.py --build` (на машине с игрой) собирает DLL и кладёт архивы в `dist/`:
`dist/StarlightCabaret-<версия>.zip` — для сайта (с адресом сервера), `dist/thunderstore/…` — нейтральный для Thunderstore.
Без `--build` упаковывается уже готовая DLL из `ci/plugin/`.

## Выпуск версии

1. Версия — в `Mod/StarlightCabaret.csproj` и в атрибуте `BepInPlugin`; описание — в `Mod/README.md` и `Mod/CHANGELOG.md` (RU + EN).
2. Проверенная DLL кладётся в `ci/plugin/` (`ci/package.py --build`), коммит в `main`.
3. GitHub Actions (`.github/workflows/thunderstore-package.yml`) собирает пакет на каждый push в `main`; сайт подхватывает
   новый архив сам.
4. Сервер мира обновляется отдельно (на своём сервере — по `docs/HOSTING.md`, раздел «Updating»).

Все изменения идут в ветку `main`; рабочие ветки после слияния удаляются.

## Лицензии

Код — MIT (`LICENSE`). Сторонние компоненты и их лицензии — `THIRD_PARTY_NOTICES.md`.

Музыка в баре: "Cool Vibes", "Bossa Antigua", "Vibing Over Venus" by Kevin MacLeod (incompetech.com), licensed under Creative Commons: By Attribution 4.0 License, https://creativecommons.org/licenses/by/4.0/ (убрана тишина по краям, выровнена громкость, пережато).

---

## English summary

**Players:** install from https://download.site.test/mods/winterevent/ (one-click installer, or import
`StarlightCabaret-<version>.zip` into r2modman / Thunderstore Mod Manager, or copy everything from `plugins/` into
`BepInEx/plugins/`; needs BepInExPack 5.4.2305). In the game: **Event Server** button in the main menu → straight into the hall (the first open room with places). Every
player and the server must run the same version; what changed is in `Mod/README.md` and `Mod/CHANGELOG.md`.

**Hosting:** see `docs/HOSTING.md` (Ubuntu 24.04, one public machine; `ServerHost/build-linux.sh` builds and installs the
Rust world, the C++ adapter, the panel and systemd units). It also sets up a web server (Caddy): a public landing page at
`https://<your domain or IP>/` with live server status and a «Log in» button to the panel at `/admin/`, protected by an
admin password the installer generates and prints once (`--domain` for a real certificate, otherwise self-signed on the
IP; section 7a of the guide).

**Building:** mod — `dotnet build Mod/StarlightCabaret.csproj -c Release` with `GameManaged` and `BepInExCore` pointing at
your game and BepInEx; world — `cd Server && cargo test --release && cargo build --release`; strings — `python3 ci/loc.py
check`; packages — `python3 ci/package.py [--build]` → `dist/`. Releases: bump the version in the csproj and the
`BepInPlugin` attribute, write the notes, commit the tested DLL to `ci/plugin/`, push to `main`; CI packages it.

License: MIT; third-party notices in `THIRD_PARTY_NOTICES.md`. Music in the bar: "Cool Vibes", "Bossa Antigua" and "Vibing Over Venus" by Kevin MacLeod (incompetech.com), licensed under Creative Commons: By Attribution 4.0 License, https://creativecommons.org/licenses/by/4.0/.
