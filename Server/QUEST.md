# Quest evening

Version 2.34.1 covers 23 rooms, including the night run, plus the estate hunt and scores.

An evening the host runs by hand: guests are dealt into teams, teams are sent
one at a time into sealed puzzle rooms, every solved room moves the estate
clock one minute toward midnight, and at twelve the estate's own finale plays.
Everything is judged by the server; a client only shows the public state and
sends button presses and ordinary movement.

## The wing

The rooms stand in a separate block far east of the estate (`quest.bounds`,
map-local `[150,-85,290,25]`). There is no door: a player gets in and out only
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
hall or the train at any time between rooms. A member who leaves a running
room (sent to the hall with `home`, dropped, or back after a drop: in the
team again by their name, but in the hall) is not waited for: the rooms count
the members in the room.

A new deal clears old team reservations for disconnected guests and keeps
their scores. A room with nobody left inside closes as skipped. The night
run checks the team's occupied berths instead.

The telegraph, photolab and library move a remaining teammate to an empty
side. One player left alone takes the controls and sees the missing reader's
clue (`state.solo`). The floor shares its path if the current guides leave,
including after the swap. A floor with no walkers or a safe with no partner
to read the manual closes as skipped. A lone survivor can lift the mail sack,
read the balance from the floor and see the snowman plan from the yard.
These adjustments do not lower the minimum team size for starting a room.
When two players hold a range ball, the final hand to release it gets the hit.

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
| `reset` | | clear teams, runs, results and the clock; everyone in the wing returns to the hall (the level stays) |
| `difficulty` | `level` `easy`/`normal`/`hard` | the level rooms started from now on are played at; a running room keeps its own |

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
| `wardrobe` | Follow the clues to the tags, unlock the frame and carry the missing half back. Each guest wears a different costume from the photo. Everyone holds the pictured expression together. |
| `sequence` | Enter the code in order. The reader calls groups of three through the glass. Normal rotates key labels between groups and preserves complete groups on a mistake. A wrong press can start the retry if it matches its first sign. |
| `scale` | released weights resting on the plate add up to the drawn target |
| `deliver` | the named prop rests in the zone; with `all_hands` it weighs 2.6 kg per member in the room, too much for fewer hands (a member sent home or dropped takes their share along) |
| `sort` | every prop of each kind rests, released, in the bin drawn for that kind |
| `reach` | the button is pressed (it is placed where only a built stair of crates reaches) |
| `floor` | All walkers reach the goal, then swap roles with the gallery guides and cross a new route. A wrong step, jumping over an unsafe tile or going around the grid resets all walkers on a new path. Only players who stepped off the route incur a mistake. If no walkers remain, the room is skipped. |
| `boiler` | every valve's pressure stays inside 35–65 for fifteen seconds; pressure rises by itself, a press vents, a gauge that reaches 100 blows back to 50 and counts a mistake |
| `memory` | Match every pair. Each two consecutive matches gives a timed blue preview in another drawer. This does not open it or earn a match. A mismatch closes both drawers and clears the streak. |
| `mirrors` | Align each hand with its notch. Each press turns two adjacent mirrors by a quarter turn. Once the beam reaches the receiver, team members occupy one plate each, up to all plates, for one second. |
| `gather` | everyone in the room stands in the goal zone; a player or plank that falls below `fall_below` is put back |
| `pipes` | water entering the wall on the left reaches the outlet on the right and holds for a second; a press turns one section a quarter (straight, elbow and tee sections; the drawn layout always has a way through) |
| `order` | the drawn recipe is laid on the counter one ingredient at a time, in order; a wrong ingredient counts a mistake and puts every prop of the room back |
| `plates` | the lever is pulled while exactly the drawn number of members stands on every plate (the counts leave one member free for the lever; drawn again for the people in the room when one goes) |
| `sort` with `secret` | as `sort`, but clients only write the catalogue out for a member standing on the gallery (over its deck and above 2.2 m: height alone is furniture) |
| `toss` | a ball comes to rest in each tub of the drawn order; a ball in the wrong tub clears the count, a member who steps over the line is sent back, a ball lying on the field comes home |
| `relay` | the frame carrying the called sign is pressed while it is called, `length` times running; the called sign changes every `window` seconds, a missed window or a wrong frame clears the run |
| `cellar` | the marks whose signs are on the board are pressed in order; clients only draw a mark near the room's one `lantern` prop |
| `simon` | the tune the bells play is rung back; it grows by a note for `rounds` rounds, a wrong bell replays the same tune, nobody rings while the bells play |
| `voyage` | the team, seated on the express for one lap, presses the signs hanging over the line in the order it passes them, before the train is home again |
| `loom` | Catch the moving needle in the gold band at the assigned station. Finish the last sweep on every lit station together. |

### Wardrobe

Read the clue and search the matching piece of furniture with the interaction key.
Each find leaves a numbered tag on display. Remember its symbol or ask a teammate to
read it back. After the last tag, press the symbols on the lock below the frame.
The lock reveals one last clue. Search there, grab the photo half and carry it to
within 1.1 m of the frame. Copy the restored portrait using **Esc → Skins** and
the expression wheel.

| Difficulty | Tags | Lock order | Wrong key | Hold the pose |
| --- | ---: | --- | --- | ---: |
| Easy | 2 | First to last | Keep entered symbols | 1 s |
| Normal | 3 | First to last | Clear entered symbols | 1 s |
| Hard | 4 | Last to first | Clear entered symbols | 4 s |

The team shares discoveries. A wrong search marks that spot empty for the current
clue and counts once. The next clue clears empty marks. A mistake keeps all tags.
Easy and active hints point out the current spot or the next key.

Update the client, server and map together. The server publishes only the current
`state.photo.riddle` and the collected `trail` of spot and sign pairs. `need` counts
required tags and `entered` counts accepted keys. Search buttons use spot indices.
The four `puzzle.photo.keys` follow them in order from left to right. Every
Wardrobe press includes the run's `begun` and `state.photo.attempt`. A changed
search or key state advances the attempt so delayed teammate presses cannot affect
the next clue. Stale or incomplete pairs return `stale_sweep`.

### Aurora Loom

Since 2.34.1 the client includes the room's `begun` tick and the current state's `attempt` in every Loom
`quest_press`. A stale or incomplete pair returns `stale_sweep` before any interaction. Rooms other than Wardrobe and Loom
and the estate hunt keep their ordinary button messages. The needle estimates when a press would
reach the server using the peer's smoothed round-trip time, capped at 160 ms. The clock never moves
backward during a session. Extrapolation stops 250 ms beyond the last observed server tick.

One to four guests stand at numbered looms. The active station rotates after each successful stitch.
The needle changes direction and the target moves. The server checks the owner, reach and arrival tick
of each press. The client draws the same sweep on the cabinet and the HUD using the shared clock.

| Difficulty | Stitches | Sweep | Gold band either side of centre | Room limit |
| --- | ---: | ---: | ---: | ---: |
| Easy | 6 | 3.6 s | 500 ms | 270 s |
| Normal | 8 | 3.2 s | 400 ms | 180 s |
| Hard | 12 | 2.8 s | 300 ms | 135 s |

Within 140 ms of centre, a catch is perfect. The server allows 120 ms extra at the trailing edge
for message delivery. A miss or an unattended sweep clears the streak and restarts that stitch after
1.1 seconds. Completed cloth stays in place. The final stitch lights two stations if there are partners,
or one for a solo player. Both catches must land on the same sweep in either order. A departure
vacates the station and restarts an affected sweep without a penalty.

### Two-player boiler

Two players cover all four wheels. Player A has 1 and 3, player B has 2 and 4.
The pair alternates between wheels on the same side, 5.2 m apart. A press vents 14.
The arrows light at 50 on Easy and Normal, 51 on Hard. Hard still passes 5 to the next valve.
When a larger team falls to two, the world keeps the pressure and hold progress and
switches the existing rate draws to the paired table. The minimum entry remains two.

| Players | Easy | Normal | Hard |
| --- | --- | --- | --- |
| Two | 30–70 for 10 s, +2.1–2.3/s | 35–65 for 15 s, +2.2–2.4/s | 36–64 for 20 s, +1.2–1.4/s |
| Three or four | 30–70 for 10 s, +2–5/s | 35–65 for 15 s, +3–7/s | 40–60 for 20 s, +3–8/s |

### Belfry and Snowman yard

During playback, `position` is the one-based beat in the current phrase. It returns to zero during pauses and the team response.
`beat` counts the starts of notes across retries. Only the current cue is sent. On Hard the player sees the rhythm and hears the pitches, with no per-bell visual cue during playback.

In the Snowman yard, look down with empty hands and use the interaction key to pack snow. The raised gallery has no snow underfoot.
Throwing a held snowball takes priority over packing another.

### Creaky Floor

On Hard, a new route starts the lamp at the entrance, including after a mistake.
The clock and penalties carry over. During a blackout, `state.lamp` stays at the
end of its sweep and `state.lamp_rows` drops from 2 to 0. Hide the lamp and all
chalk until it lights again. The safe tiles stay the same and walkers can keep
moving. On Easy and Normal, `state.lamp` stays at −1 for the full path.

Hard also sends `state.lamp_started`, the server tick when the sweep starts.
Use the latest movement or world tick to advance one row every
0.75 seconds. If both streams stall, the lamp can keep moving for up to six
seconds. This presentation clock has no effect on gameplay or scoring. On
the second crossing, add two seconds of darkness after the lit interval at
each end. Freeze on the server's last window during the finale. Older servers
send only the current window.

`state.slots` preserves the original actor order on every difficulty, including
absent players. Slots are zero-based. Even slots walk first and odd slots walk second.
If the player's gallery position and the role for `state.half` disagree, hide
the lamp and chalk and show the role change until both updates have arrived.
When no guide remains, show the lit part of the path to the remaining walkers.

On Hard, hold the opening two rows at room entry and again at the role swap.
A player still loading the room may receive the first route after the rest
of the team. For each crossing, `state.lamp_waiting` lists the players who
have yet to confirm readiness. The provisional `state.lamp_started` is a
deadline 15 seconds after entry to allow for loading the room. The room
is already loaded at the role swap, so its deadline stays at six seconds.

Wait for the local avatar to enter the room bounds, since the wing assignment
can arrive first. Once a listed client finishes rendering one frame of the
opening in its assigned role, send one reliable `floor_ready` command. Use the room's `begun` and send the
provisional `lamp_started` in the existing `swap` field on both crossings.
Each confirmation applies only to its sender and the matching opening.

When everyone still in the room is ready, the server sets `lamp_started` to
the current tick. The full 0.75-second opening interval starts then. The
deadline releases the lamp if a client never responds. Movement and the
room clock continue throughout. A wrong step starts a fresh sweep immediately
and cancels any pending confirmations.

For each active Hard participant, the player's role in owner motion frames
also carries `floor_clock: [begun, half, fall count, released start]` once the
lamp is released. Only use it for the matching room run, crossing and
`state.fell[1]`. The earlier of the matching start ticks is authoritative
because the provisional deadline can only move earlier. Keep that tick until
the route changes. The role, path and readiness still come from the room.

Run `dotnet run --project ci/floor-tests` from the repository root to check
the client timing, delayed packets and both orders of role updates.
To check saved four-client runs, pass the audit directories to
`dotnet run --project ci/floor-sync-tests -- <directory> ...`.

## Levels

The host sets the evening's level on the console (Teams view, «Уровень сложности»). A room takes the level
it is started at and keeps it; results, the checkpoint and the snapshot carry it. Normal is every room as
authored, draw for draw. Easy and hard change each puzzle through its own parameters:

| | easy | hard |
| --- | --- | --- |
| every room | time ×1.5, the hint at half its authored time; a slip is forgiven where a puzzle has one: the mistake is counted, what was done stays done (codes, recipe, tubs, the relay's run, the night run) | time ×0.75, no hint unless the host gives it; every mistake takes 10 s off the clock (memory's mismatches excepted: they are how the pairs are learnt) |
| `wardrobe` | Two guided tags and a forgiving lock | Four tags in reverse, a concealed photo half and a four-second pose |
| `sequence` | Two fewer keys, fixed numbers, no progress lost on mistakes | Three more keys, up to 12. Labels rotate every three. A mistake restarts the full code. |
| `scale` | a weight fewer in the target | a weight more |
| `deliver` `all_hands` | 2.3 kg a member (still too heavy for one fewer, up to four) | 2.75 kg a member: barely off the floor |
| `sort` | | a prop set down where another kind belongs is a mistake and goes back; the bins carry numbers only and the board the catalogue |
| `floor` | at most one tile sideways per row, full path visible to guides | On the 7 × 12 floor, even the shortest route requires at least 6 sideways steps on crossing one and 8 after swapping. The lamp reveals two rows and moves one row every 0.75 s. On crossing two it goes dark for 2 s at each end before reversing. |
| `boiler` | Hold for 10 s using the team table above | Hold for 20 s with backflow using the team table above |
| `memory` | two pairs fewer (the last drawers are out of play, `-2`); a mismatch shows 3 s | a mismatch shows 0.75 s (1.5 at normal) |
| `mirrors` | putting them right one after another always works | the last mirror always needs the parity trick (two quarters off) |
| `pipes` | the way through runs along one row | it changes row in every column |
| `order` | recipe a step shorter | a step longer |
| `plates` | | a second load is drawn once the first is right |
| `toss` | a tub fewer | a tub more |
| `relay` | a sign fewer, 2 s more a sign | a sign more, 2 s less |
| `cellar` | a mark fewer | a wrong mark moves the signs to other marks (the board's stay); the length stays, a 2.17 client draws that many |
| `simon` | a round fewer, from a tune a note shorter | a round more |
| `voyage` | the first signs only (two fewer) | each sign must be in the lock before the train passes the next, else the lock clears; the lap is the clock at every level |

A solved room pays every member 3, 5 or 8 points (`quest_defs.levels`). The snapshot's `started` is moved so
that `limit - (tick - started) / 30` with the room's authored `limit` is still what is left: a client without
levels counts down right (on easy it shows the authored limit until less is left); a client with them uses
`begun` (the real start), the run's `limit` and `penalty`. What a level drew that a 2.17 client reads from the
room's definition comes with the state (`hold`, `band`, `pairs`, `length`, `window`, `rounds`, `first`,
`round`, `strict`, `in_time`, `passed`); such a client shows the authored numbers there.

The night run is not a room of the wing. Starting it needs the train parked at
home (`train_away`) and berths for the whole team (`train_full`); the server
seats the team and sends the train round the long way. Riders keep
`wing: null`; their presses are matched to the room through their team, need a
berth (`not_aboard`), and nobody can change the train's direction until the
run ends (`voyage_running`). It ends unsolved when the train stops at home.

Answers are drawn per run. They are part of the public room state
(`quest.rooms[i].state`) because the puzzles are about cooperation, not
secrecy from a packet sniffer: a board that only half the team can see is
enforced by the room's geometry, and where a clear glass or a gallery does not
hide it by itself, by the client writing it out only on the reader's side (the
telegraph's code, the photolab's called sign) or on the gallery's deck (the
floor's path, the library's catalogue).

## Hide & Seek and Tag

Open **Host → Points → Hide & Seek and Tag**. Choose the game and duration, then open signups.
Guests on foot in the estate press **P** to join or withdraw. The host can change the list before
starting. Only the selected players move to the starting area. A scavenger hunt and a game cannot
run together. Guests outside the roster can keep playing in the estate and quest rooms.

| Game | Guests | Default | How to win |
| --- | --- | --- | --- |
| Hide & Seek | 3–30 | 4 min including 30 s to hide | Stay hidden until time runs out, or find everyone as an original seeker. Winners earn 5 points each. |
| Classic Tag | 3–16 | 3 rounds of 60 s | Pass the star by touch. Each player without the star at the bell earns 2 points. Fewest losses wins the match. |
| Freeze Tag | 3–30 | 2 min | Freeze every runner, or keep at least one runner free. Everyone on the winning side earns 5 points. |

Hide & Seek starts in the hall. One seeker per eight players waits behind a dark screen.
Look at a hider within 4 m and press the interaction key to recruit them as a seeker.
Players can use footprints as clues. Hiders give off bell sounds in the final 30 seconds.

Both Tag variants use the lights around the pond as a boundary. Chasers move 8% faster.
The server checks distance and visibility for every touch. In Classic, the previous chaser is
protected for 3 seconds. In Freeze Tag, touch a teammate who has been frozen for at least a
second to free them. They get 3 seconds of protection.

Servers advertise `quest_defs.party`. The existing `quest` action carries these commands.

| Sender | Command |
| --- | --- |
| Host | `{"do":"party_open","mode":"hide","seconds":240}` |
| Guest | `{"do":"party_join","join":true}` |
| Host | `{"do":"party_start","actors":[1,2,3]}` |
| Seeker | `{"do":"party_catch","target":2}` |
| Host | `{"do":"party_stop"}` |

Modes are `hide` (120–360 s), `tag` (30–120 s per round) and `freeze` (60–240 s).
Zero selects the default. The server publishes `quest.party` with participant IDs, roles,
protection, the current phase, its absolute end tick and results. A stop cancels the current
round and retains points from completed rounds. Live roles expire on restart. Points persist
in the evening scores with ledger kind `party` and the mode in `detail`.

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

When `defs.hunt.clear` is true, the host can send `{"do":"hunt_clear","round":n}`
with the current hunt's round number. This clears the active or finished hunt,
including its hints, and leaves the scoreboard, find counts and puzzle rooms intact.
A missing or replaced hunt returns `hunt_changed`.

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
"quest": {"minutes":3,"struck":0,"difficulty":"normal",
  "teams":[{"id":1,"name":"Лисы","members":[4,7],"place":"telegraph"}],
  "rooms":[{"id":"telegraph","team":1,"started":5321,"remaining":212,"mistakes":1,"hint":"","state":{…},
             "level":"normal","begun":5321,"limit":300,"penalty":0}],
  "results":[{"team":2,"room":"scale","outcome":"solved","seconds":141,"mistakes":0,"level":"normal"}],
  "scores":[{"actor":4,"name":"…","points":25,"finds":2,"rooms":1,"here":true}],
  "hunt":{"round":3,"kind":1,"count":3,"running":true,"remaining":212,"items":[[x,y,z]],"found":[{"actor":4,"name":"…"}],"hint":null},
  "board":false}
```

The static part (titles, geometry of buttons and zones, limits) is published
once as the room property `native_quest`. Teams, runs and the clock live in
memory only: a backend restart ends the evening and returns nobody to a room.

## Checks

`tests/quest_loom.rs` drives the public room clock and actions for all twelve team size and difficulty
combinations, including wrong owners, reach, misses, the paired finish and a departure mid-sweep.

`tests/quest.rs`: tests that play every room on foot (walking, carrying,
pressing) through the public action interface, including a failed attempt for
each rule that sends a player back, and all 21 rooms again at each level from
what they show (the sort rooms, the mirrors, the chest and the warehouse with
simulated hands and jumps); one test, ignored, shows the warehouse button
reached off the corner crate pile without a crate moved (for the audit); what each level draws, room by room, and that a 2.17 client's
clock stays right. `quest.rs` `level_regression`: the mirrors' parity trick and
memory's peek per level. The client side is checked in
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
