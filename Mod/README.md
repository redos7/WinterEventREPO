# Starlight Cabaret · The Frostline Circuit

A Christmas stand-up venue for R.E.P.O. A thirty-seat cabaret with twelve tables opens into a cloakroom, a ribbon workshop, a fireside bell lounge, and a snowy courtyard. Outside, lantern walks run between snow-covered spruce, a parcel sleigh, and a brass star beacon. Look southeast from the garden toward the clock tower for the moon. The archive has a raised book gallery. The observatory opens into an octagonal glass dome, and an uneven ice vault winds over the optical bench. From the courtyard you can watch clouds cross the cratered moon. In the main room, a band of light travels up the decorated fir while the tabletop candle flames bend gently at their wicks.

## Install and visit

Import StarlightCabaret-1.7.0.zip as a local mod in r2modman or Thunderstore Mod Manager and launch modded R.E.P.O. Install the same version on every participating client. The ZIP contains the full map. To install manually, copy plugins/StarlightCabaret.dll to your profile's BepInEx/plugins directory and replace any earlier copy.

Press **F5** in a playable lobby or within seven metres of the mission truck's level point to visit. You arrive facing the stage. Turn around for the cloakroom, workshop, bell room and garden. Press **F5** in the venue to return to your departure point, or press **E** at the brass-star return door in the cloakroom. The existing lobby configuration determines player capacity. The venue is an optional annex within the current game scene.

## Take a seat

Approach any of the 30 main-room chairs, look at its cushion or back, and press **E** to sit. Look around to watch the stage or talk to your table. Press **E** again to stand, or **F5** to leave directly. Everyone in a multiplayer room shares the same chair occupancy. Aim at the table itself for gifts and candlelight.

## Ride the Noël Express

Go through the east opening in the snowy courtyard fence. The green platform canopy marks the cabaret stop. Press **E** beside the stopped open carriage to board. Four players can ride together. Press **E** again to depart. Press **E** while moving to brake. Hold **E** for a moment or press **Q** when stopped to step onto the path. **W** selects Frost Halt, **S** selects the cabaret, and **Space** applies the brake. All four riders can operate the train. On foot, press **E** at a platform pedestal to dispatch a parked train or call it from the other end. The red reverser between the coach and engine also accepts **E**.

From Cabaret, the first leg follows the station road to Frost Halt. The train pauses there for four seconds and then takes the long return through the cedar cutting, over Glasswater trestle and around the northern birch grove. The locomotive and carriage follow the bends separately.

The room host drives one rail-guided rigidbody with longitudinal traction and braking. The train body, benches and buffers have physical collision. A whistle sounds on departure and the exhaust cadence follows the distance traveled. Install 1.7.0 on the host and all riders.

## The Winterglass Line

Follow the courtyard lanterns to the snow-covered clock tower. The ticket parlour and glassy blue icehouse have separate garden entrances. Both routes lead to Platform 03 and its working miniature steam railway.

Use **E** at the ticket press to power the icehouse projector. Follow the beam to its first dark turn and rotate the brass mirrors until the light reaches the receiver. Another player can ring the platform bell as soon as the signal is ready. Watch the model locomotive and keep an eye on the lost luggage. The keeper left a wind-up keepsake inside. The train can make another trip once it returns.

## The Midnight Post

Behind the west wrapping workshop is the dead-letter archive. Follow the stair to the upper reading desk for the night clerk’s duplicate manifest. A locked music chest has three seal buttons. Use **E** to examine a dispatch letter, a tag on the garden sleigh, and the star atlas in the observatory beyond the east bell lounge. Players can investigate in any order and share their discoveries. **J** opens the dispatch journal. Return to the chest, match each seal to its delivery time, and approach the individual button to stamp it. A correct sequence opens the hinged chest and raises a miniature rotating carousel that plays a twelve-note tune. Wind it again after the music ends.

## Meteor watch

Use **E** at the brass telescope to turn its mount. The comet bearing starts a short meteor shower above the northern grounds. The moving trails are visible from the courtyard and through the observatory roof. The telescope can be cycled for another show.

## Candlelight encore

Press **E** at an unoccupied interaction point beside any main-room table to raise that row’s lanterns. Signal one table in each of the three rows within 25 seconds. Golden stars rise from back to front and the table lights brighten across the room. Both solo visitors and groups can trigger the encore. When carrying a parcel, the table interaction delivers the gift first.

## The lantern ceremony

1. Visit the teal wrapping bench in the west workshop. Press **E** to assemble the brass star.
2. In the east lounge, stand in front of the three brass bells. Press **E** at the low, high and middle bells, in that order. The largest bell plays the low note. The smallest plays the high note. The prompt shows the bell in reach and the next note. A wrong note restarts the melody.
3. Walk into the courtyard and press **E** at the brass star sculpture. The beacon lights up. Return to the workshop to reset the ceremony.

Players can perform different steps. Photon room properties synchronize the railway signal, train, luggage door, keepsake, lantern ceremony, postal evidence, lock, telescope bearing, timed shows, stage lighting and gifts. Correct melody notes sound for visitors in the venue. Free-play bell taps and the firepit activity are local.

## Around the estate

- Hold **E** near the garden fire to toast a marshmallow. Release it when the prompt says golden.
- Press **E** at the stage microphone to toggle its spotlight. Speech uses the game’s usual voice chat.
- Press **E** near a parcel under the indoor Christmas tree. Carry it to a cabaret table and press **E** to deliver it. Away from a table or activity, **E** returns the parcel to the tree.
- The cabaret's twelve tables have thirty modeled seats in three staggered rows. The furniture has static collision. Snowfall is local visual weather.

Visit and interaction keys can be rebound in the BepInEx configuration for winterevent.starlightcabaret. Built against the installed Windows game using Unity 6000.3.28f1 and BepInEx 5.4.2305. The model, seven glTF animation clips, install package and collision routes were checked offline. Simulated peers exercised the actual puzzle and encore code, including shared mirrors, train travel, the complete Frostline circuit with two riders, moving host migration, the persistent luggage door, wrong answers, late arrivals, expired votes and replay timing. In-game appearance and multi-client behavior still need a live playtest.
