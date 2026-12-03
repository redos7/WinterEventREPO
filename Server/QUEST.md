# Quest evening

Status: 2.13.0 (backend, client, twenty rooms, the night run, the hunt and scores).

An evening the host runs by hand: guests are dealt into teams, teams are sent
one at a time into sealed puzzle rooms, every solved room moves the estate
clock one minute toward midnight, and at twelve the estate's own finale plays.
Everything is judged by the server; a client only shows the public state and
sends button presses and ordinary movement.

## The wing

The rooms stand in a separate block far east of the estate (`quest.bounds`,
map-local `[150,-85,245,25]`: three rows of rooms). There is no door: a player gets in and out only
by server teleport, and each player carries `wing: Option<room>` which selects
the bounds they are clamped to and where a fall respawns them. `warp` in the
snapshot counts teleports so that a client can drop its movement prediction
instead of smoothing across the jump. A client older than 2.10.0 has no wing
geometry; its player still stands on the server's floor but sees nothing.

Players of one team are warped to the room's spawn points when the host starts
it and back to the hall when it ends, whatever the outcome. Teams that have
not played yet wait on the excursion train (five carriages, twenty berths; the
first carriage is left for people boarding from the platform): dealing teams
seats every team that fits as a whole, and the host can send a team to the
hall or the train at any time between rooms.

## Commands

All of these are `{"action":"quest","command":{"do":…}}` and need the host
stage role (`host_required` otherwise).

| do | fields | effect |
| --- | --- | --- |
| `deal` | `size` 1–8 | split all guests into teams of `size` in actor order, seat them on the train |
| `assign` | `actor`, `team` 0–8 | move one player (0 removes); refused while either team plays |
| `rename` | `team`, `name` ≤24 | team name shown on boards and in the console |
| `send` | `team`, `place` `hall`/`train` | move a resting team |
| `start` | `team`, `room` | teleport the team in and start the clock; one team per room, one room per team; `team_too_small` / `team_too_large` outside the room's limits |
| `hint` | `room` | publish the room's hint now (it appears by itself after `hint_after` seconds) |
| `skip` | `room` | end the run without a minute |
| `finale` | | strike midnight now |
| `reset` | | clear teams, runs, results and the clock; everyone in the wing returns to the hall |

Players act with `{"action":"quest_press","button":n}` (within 2.2 m of the
button, valve, drawer or mirror, in the room their team is running) and with
the ordinary prop grab. Operators have `role_goto{actor}` (jump next to a
player, into their room if they are in one) and `role_follow{actor}` (keep
station two metres behind them; `actor:0` releases). A follow is let go, and the
camera stays where it is, when the server puts the followed player somewhere
else: their room starting or ending, the host sending them to the hall or the
train (a step back to their own spot in the room they play is followed). What
moves a team moves its members only; `home` on the operator moves the camera,
and `gather` calls in guests only.

## Rooms

`quest.rooms[]` in the map: `id`, `title`, `center`, `size`, `board`
(x,y,z,yaw of the wall board), `spawns` (four to eight; their number is the
largest team), `min` (the smallest team the puzzle works for, default 1: two
for rooms built on two roles), `limit` and `hint_after` in seconds,
`hint`, `props` (indices of the map props that belong to the room and are put
back when a run starts) and `puzzle`:

| type | solved when |
| --- | --- |
| `wardrobe` | the team wears exactly the drawn set of costumes and all show the drawn face at once, for a second |
| `sequence` | the drawn code is pressed in order; a wrong button clears the entry and counts a mistake |
| `scale` | released weights resting on the plate add up to the drawn target |
| `deliver` | the named prop rests in the zone; with `all_hands` it weighs 2.6 kg per member, too much for fewer hands |
| `sort` | every prop of each kind rests, released, in the bin drawn for that kind |
| `reach` | the button is pressed (it is placed where only a built stair of crates reaches) |
| `floor` | every walker (every second member; the others start on the gallery and guide) stands in the goal zone; a tile off the drawn path sends that player back, jumping over it included |
| `boiler` | every valve's pressure stays inside 35–65 for fifteen seconds; pressure rises by itself, a press vents, a gauge that reaches 100 blows back to 50 and counts a mistake |
| `memory` | all pairs are found; two open drawers that differ close again and count a mistake |
| `mirrors` | the beam reaches the receiver while the floor plates are stood on; each press turns that mirror and the next one a quarter |
| `gather` | every member stands in the goal zone; a player or plank that falls below `fall_below` is put back |
| `pipes` | water entering the wall on the left reaches the outlet on the right and holds for a second; a press turns one section a quarter (straight, elbow and tee sections; the drawn layout always has a way through) |
| `order` | the drawn recipe is laid on the counter one ingredient at a time, in order; a wrong ingredient counts a mistake and puts every prop of the room back |
| `plates` | the lever is pulled while exactly the drawn number of members stands on every plate (the counts leave one member free for the lever) |
| `sort` with `secret` | as `sort`, but clients only write the catalogue out for a member standing on the gallery |
| `toss` | a ball comes to rest in each tub of the drawn order; a ball in the wrong tub clears the count, a member who steps over the line is sent back, a ball lying on the field comes home |
| `relay` | the frame carrying the called sign is pressed while it is called, `length` times running; the called sign changes every `window` seconds, a missed window or a wrong frame clears the run |
| `cellar` | the marks whose signs are on the board are pressed in order; clients only draw a mark near the room's one `lantern` prop |
| `simon` | the tune the bells play is rung back; it grows by a note for `rounds` rounds, a wrong bell replays the same tune, nobody rings while the bells play |
| `voyage` | the team, seated on the express for one lap, presses the signs hanging over the line in the order it passes them, before the train is home again |

The night run is not a room of the wing. Starting it needs the train parked at
home (`train_away`) and berths for the whole team (`train_full`); the server
seats the team and sends the train round the long way. Riders keep
`wing: null`; their presses are matched to the room through their team, need a
berth (`not_aboard`), and nobody can change the train's direction until the
run ends (`voyage_running`). It ends unsolved when the train stops at home.

Answers are drawn per run. They are part of the public room state
(`quest.rooms[i].state`) because the puzzles are about cooperation, not
secrecy from a packet sniffer: a board that only half the team can see is
enforced by the room's geometry.

## The hunt and the scores

Between rooms the host can hide things around the estate: `{"do":"hunt","count":1..8}`
picks that many of the map's `quest.hunt` places (`at`, a point about chest
height, and `area`, the name used in hints), preferring ones nobody stands
near, and lets each thing drop onto whatever is under its place. One of six
kinds is drawn for the round; clients name and draw it. A guest standing within
1.9 m takes a thing with the ordinary `quest_press` (outside a room that action
means this; staff do not play). `hunt_hint` publishes the areas that still
hide something, `hunt_stop` ends the round, and it ends by itself with the
last find or after five minutes.

A client is told where a thing lies only after some player on foot has come
within seven metres of it: the snapshot's `hunt.items` lists those and no
others, so reading the packets does not find them.

Scores are per player and live as long as the evening: ten points for a find,
five to every member of a team for a solved room, `{"do":"score","actor":…,
"delta":…}` by hand, `scores_reset` to clear. The snapshot's `scores` lists
every guest present and everybody who has earned something, best first; a
player who leaves keeps their line (`here:false`). `{"do":"board","show":true}`
asks clients to put the scores on the stage screen.

## Snapshot

```json
"quest": {"minutes":3,"struck":0,
  "teams":[{"id":1,"name":"Лисы","members":[4,7],"place":"telegraph"}],
  "rooms":[{"id":"telegraph","team":1,"started":5321,"remaining":212,"mistakes":1,"hint":"","state":{…}}],
  "results":[{"team":2,"room":"scale","outcome":"solved","seconds":141,"mistakes":0}],
  "scores":[{"actor":4,"name":"…","points":25,"finds":2,"rooms":1,"here":true}],
  "hunt":{"round":3,"kind":1,"count":3,"running":true,"remaining":212,"items":[[x,y,z]],"found":[{"actor":4,"name":"…"}],"hint":null},
  "board":false}
```

The static part (titles, geometry of buttons and zones, limits) is published
once as the room property `native_quest`. Teams, runs and the clock live in
memory only: a backend restart ends the evening and returns nobody to a room.

## Checks

`tests/quest.rs`: twenty-seven tests that play every room on foot (walking,
carrying, pressing) through the public action interface, including a failed
attempt for each rule that sends a player back. The client side is checked in
the real game by a private scenario: the host's desk through the Esc menu, a
guest walking a code in, the operator's jump and follow, the train, then each
room of the second set entered and acted in (a pipe turned, a plate stood on,
the called frame pressed, the first round of bells rung back) and the night
run ridden and solved.

## Authoring

`Authoring/quest_wing.py` is the single source. It writes the server
description (`Server/data/quest.json`, room props in `quest_props.json`), the
client collision and lamps (`Mod/Quest/wing.json`) and the layout that
`Authoring/quest_blender.py` turns into `Map/QuestWing.glb` with Blender: room
shells, generated dressing models and one baked 2048² light texture per room.
`python3 Server/export_map.py Server --props-only` merges it into
`Server/data/cabaret.json`. `quest.valid()` refuses a map whose rooms overlap
the estate, each other, or name props that do not exist.
