# Starlight Cabaret 2.3.0 — native preview

## Ручная установка — сначала

1. Создайте отдельный профиль R.E.P.O. в r2modman. Установите BepInExPack.
2. Откройте **Settings → Profile → Import local mod** и выберите этот ZIP.
3. Запустите игру через **Start modded**. Нажмите **Join Native Event Server** и выберите **RED Native Test**.
4. У всех участников должна быть эта же native-версия. Обычный WinterEvent 2.2.x использует другой протокол.

**JustLateJoin, Haulnet, MorePlayers и моды сетевой синхронизации для этой проверки не нужны.** Не включайте их в тестовом профиле. Старый игровой профиль сохраните.

Вручную без импорта: закройте игру, распакуйте `BepInEx/plugins/StarlightCabaret.dll` в папку `BepInEx/plugins/` выбранного профиля. Удалять другие моды не нужно: используйте отдельный профиль. Не держите одновременно две DLL с GUID `winterevent.starlightcabaret`.

## Подключение и управление

- Native UDP: **repo.redos7.uk:28000** (клиент уже настроен).
- Выбор комнаты в игре; F5 для входа не нужен.
- Native LAN admin: **http://192.168.50.82:5091/**.
- Luxon native monitor: **http://192.168.50.82:5089/**.
- Существующий сервер на порту27000 пока сохранён отдельно. Эта сборка не является его клиентом.

Серверный процесс — Rust/Rapier + нативный Luxon, без Unity/Mono/Wine и без серверного игрока. Unity работает только у игроков как представление. Комнаты, физика, места, подарки, головоломки, поезд и прогресс контролируются сервером. Вход в голосовую комнату привязан сервером к участнику игры. Сброс мира выполняется из LAN-панели.

## Что проверять

Вход первого и второго игрока, отсутствие сервера в списке, движение/столкновения, кресла, подарки, поезд, почта, церемония, фонари, железнодорожная головоломка, голос и mute/PTT; выход всех и повторный вход в тот же мир. Голосовой транспорт проверен, настоящие микрофоны и звук проверяются игроками.

Это **тестовая нативная версия Cabaret, не полная замена всей R.E.P.O.** Кампания, враги, ragdoll и общее перетаскивание предметов/друзей в Rust не перенесены. Нативная капсульная физика не заявлена как точная копия PhysX. Внешний вид, FPS и полноценную игру проверяет RED.

Сборка локальная, не артефакт официального main CI. Исходный репозиторий: https://github.com/redos7/WinterEventREPO . Точная локальная ветка `red/native-luxon`, база `77ecd1055bb47b5daa24161e690ceb6edfa727ff`; изменения исходников находятся в приложенном `SOURCE.patch`. Игровые DLL в пакет не включены.

## Manual installation (English)

Create a separate r2modman REPO profile, install BepInExPack, then Settings → Profile → Import local mod → select this ZIP. Launch Start modded → Join Native Event Server → RED Native Test. All participants need this native build. JustLateJoin/Haulnet/MorePlayers/network-prediction mods are not required. Keep your original profile. The native endpoint is repo.redos7.uk:28000; the original27000 service remains separate. This is a local native Cabaret preview, not a full rewrite of the REPO campaign. Real gameplay, microphone audio and rendering are not certified by the headless structural checks.
