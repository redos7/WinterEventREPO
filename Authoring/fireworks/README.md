# Fireworks over the stage and Ledyanka

The host desk starts a 16-second show with 20 bursts. The slider supports 8–60 seconds on worlds that send `stage_roles.fireworks_seconds`. The train whistle triggers a separate 12-second, 15-burst show over Ledyanka while the engine is passing the village. The two shows can run together.

## Choreography

`Mod/FireworkScore.cs` schedules eight-second phrases backwards from a nine-burst finale. The opening alternates with a second sequence on longer shows. The last willow opens 3.4 seconds before the end so the gold trails have time to fall. When editing the timing, check that each duration from 8 through 60 has strictly increasing bursts, its first launch after the start, and its final willow at the same offset from the end.

`Mod/FireworkFigures.cs` adds low palm fans with splitting tips, an unwinding spiral and a double five-point star. The figures face the seats or the rail bank in world space. The hall uses the room's end tick and the village uses the whistle timestamp. The renderer samples trails at fixed times so a late arrival gets the current picture without replaying the earlier sounds.

## Sound sources

The five originals in [raw](raw/) came from Unity AI using ElevenLabs Sound Effects V3. Each WAV has its original Unity AI receipt with the prompt, duration, source checksum and charge. The set cost 11 Unity credits.

Run `python3 Authoring/fireworks/master.py` with ffmpeg and ffprobe installed to rebuild the five mono, 44.1 kHz PCM16 files in Audio. This uses the shop's shared audio conversion and true peak checks. It makes no network calls.

The lift uses a rising band of filtered hiss over the initial thump. The peony and willow use distinct reports with short outdoor reflections. The crackle and glitter use different sections of the generated recordings, including pitched flecks cut from the opening transient of the glitter take.

## Listening from the hall

EventFoley loads the clips once. FireworkSound estimates travel time from each cue to the listener at 335 venue metres per second, accounting for the time since the last rendered frame. The launch follows the comet. The initial report stays at the burst centre, with a wider spread for the shower of sparks. Each split burst saves its crackle for the secondary stars. The long willow trail has a slower, quieter shimmer.

Only the firework sources receive the distance and glass filters. Moving through the hall doors changes the treble and level gradually. The Sound Master group supplies the effects volume control and HallAcoustics supplies the room reflections. To check the mix, compare the same show from the tables, the lobby and the grounds. The glass should soften the crackle, the lobby should be more muted, and the open air should be brighter nearby and quieter farther away. The six quieter palms in the default show use only lift and report. Listen for the crackle when the five star tips split. Check for 54 cues at the tables and 41 from the railway, with no dropped sounds in the finale. Each show reuses a pool of 18 voices.

## Fireworks in the glass roof

[FireworkLight.png](raw/FireworkLight.png) is the original 1024 × 1024 Unity AI luminance atlas generated with GPT Image 2.6 Flare for 11 credits. The receipt beside the PNG records the prompt and settings. From the checkout root, pack the red channel as opacity with a white tintable surface and discard the five darkest levels to keep the edges clear.

```sh
ffmpeg -v error -i Authoring/fireworks/raw/FireworkLight.png -vf "format=rgba,colorchannelmixer=aa=0:ar=1,lutrgb=r=255:g=255:b=255:a='max(0,val-5)'" -frames:v 1 -compression_level 9 -y Mod/FireArt/FireworkLight.png
```

The top row holds a puff and a plume. The bottom row holds diffraction rays and burst smoke. FireworkTrails draws them with the room's depth test. HallFireworks samples the shared clock for the 3D stars, continuous trails, falling embers and the light on lingering smoke. The same shell positions and timing drive the audio. To check the result, look up from the seats and from beside the stage, especially during the spiral around 7.4 seconds, the star between the rings at 11 seconds and the overlapping shells around 13 seconds. Repeat the check from a moving carriage. At the end of each show all sparks, smoke, light and sounds should be gone.
