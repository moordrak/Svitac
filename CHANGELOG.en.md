<p><a href="CHANGELOG.md">Hrvatski</a> · <b>English</b></p>

# Changelog

> UI names are given as they appear in the English interface. Log lines (`log.txt`) are always in Croatian, so they are quoted as they are.

## v2.38.0
- **Mill on the lake in winter: animals have come to the glade.** A white stag with full antlers stands to the left of the mill, with three does around it.
  - The stag looks towards the mill and now and then shakes its head from side to side.
  - The does graze, raise their heads, look around, walk across the glade and turn. Each has its own routine. Near the lake they are reflected in the water.
  - The glade is to the left of the main view: you see it when the wallpaper also covers a screen on the left, on a wide screen, or when you move the scene with the slider.
- **New *Time of day* slider** in the same scene, from 12:00 to 24:00 (the default is 15:00, as before). It changes the light and colours of the whole picture, including the reflection.
  - At noon the light is white and clear, around 16:30 the sun sets and the clouds turn pink, and then blue dusk follows.
  - At night the scene is lit by a full moon. It rises behind the forest, crosses the sky and is reflected in the lake, together with stars. The mill window then glows more strongly.
  - While you move the slider, the light blends instead of jumping.

## v2.37.0
- **New 3D scene: Mill on the lake in winter.** The same landscape as Mill on the lake, now covered in snow. The scene is at the end of the list under *Generated 3D scene*.
  - Deep snow lies on the ground, roof, fence, dock and rocks. The spruces are loaded with snow and the bare treetops are white with frost. Icicles hang from the eaves and the flume.
  - The lake is frozen along the shore, with ice plates floating at the edge. The middle is open, so it still reflects the mountain and the forest. The brook runs and turns the wheel.
  - A light is on in the mill, and smoke rises from the chimney and drifts with the wind.
  - Light snow falls. The *Amount of snow* slider changes how much (0 turns it off).
  - Like the autumn one, it continues on a second screen, including a portrait monitor.

## v2.36.0
- **New 3D scene: Mill on the lake.** A photorealistic autumn landscape: a wooden mill with a large wheel on a lake shore, a snowy mountain, a low sun and a mixed forest in autumn colours. The scene is at the end of the list under *Generated 3D scene*.
  - A brook runs from the forest down the hillside into the flume, falls on the wheel and turns it. The water foams at the foot of the wheel.
  - The lake has real ripples: the reflection of the forest, mountain and sky spreads and glitters as the wind blows, and fallen leaves float on the water.
  - The wind comes in gusts of varying strength. Treetops sway, leaves flutter and fall, and the grass bends. Clouds drift across the sky and a thin mist hangs over the water.
  - The landscape continues on a second screen to the left, right, above and below the main one, including a portrait monitor. The layers are made for 2K and also work at 1080p and 4K.
- **Three 3D scenes removed:** Samurai and cherry tree, Rainy street and Dog – psychedelic. If one of them was selected, SVITAC switches to the closest one instead: Samurai and mountain range, Rainy street (dark) or Dog – graffiti.

## v2.35.0
- **Seven Christmas effects in a new "Christmas" group.**
  - *Christmas lights:* the keys are bulbs on a wire that runs row by row. Pick the mode below the colours: *Twinkle* (each bulb softly twinkles), *Chase along the wire* (colours travel along the wire), *Alternate* (even then odd bulbs light up) or *All in turn* (the modes take turns). Uses 2, 4, 6 or 8 colours.
  - *Snowfall:* snowflakes slowly fall and drift. Those that land on the bottom row stay there as a snow pile that slowly melts. Colours: snowflakes, snow pile and sky.
  - *Christmas tree:* a decorated tree on the main block with a star on F5/F6, twinkling baubles and a garland of light sliding down. The space bar is the trunk and the numpad holds gifts. Colour 1 is the tree, Colour 2 the star, the other colours are baubles and gifts (a palette changes only the baubles, so the tree stays green).
  - *Candy cane:* diagonal stripes slide across the keyboard with a shine sweeping over now and then. Uses 2, 4, 6 or 8 colours; Direction changes which way they slide.
  - *Advent wreath:* four candles (three purple, the third pink) with flickering flames on a green wreath with berries. As many burn as the current Sunday of Advent; outside Advent all four burn.
  - *Shooting star:* a golden star flies in an arc across the keyboard leaving a tail of sparks. Colour 1 is the star, the other colours are the sparks.
  - *Snowflake typing:* the pressed key flashes and a six-armed snowflake spreads out from it.
  - Like the other effects, they also extend to the mouse, memory and LED strips.
- **Nine Christmas palettes in a new "Christmas" category:** Classic Christmas, Candy cane, Snowy night, Golden glow, Vintage lights, Mistletoe, Licitar heart, Nordic Christmas and Advent.

## v2.34.1
- **Anime scene fixes.**
  - Great tree in blossom and Great tree in autumn: the trunk's bark no longer moves. Part of the trunk was wrongly assigned to the shrub beside it and swayed with it (pieces of bark shifted and grass showed through), and the hero tree's trunk and limbs bent with the wind. The hero tree's trunk and limbs now stand still and only the leaves sway.
  - Autumn sunset: the dark patch around the end of the path and the path's light trace no longer run over the edge of the forest; they end exactly at the edge of the meadow.
  - Crowns in all anime scenes are cleaner and sharper. The tiny holes in the crowns that showed the sky (at 2K and 4K they looked like white dots and noise along the edge) are filled with leaves. When neighbouring leaf clusters move apart in the wind, no more cracks open between them showing the sky (which made the edge look blurry and frayed), and the semi-transparent leaf edge is narrower and sharper.

## v2.34.0
- **Anime scenes brought to life by wind and laid out as a real world across several monitors.** Great tree in blossom, Great tree in autumn, Autumn sunset, Spring with an old pine and Autumn hillside are no longer one baked image with a sway: the layers were exported from the original engine (sky and distant landscape, clouds, three layers of trees and shrubs, ~32,000 grass blades) and SVITAC animates them on the graphics card.
  - One wind field drives everything: a light breeze plus gusts travelling from left to right, in cycles of varying strength over 20 minutes (from calm to strong wind), instead of a loop of a few seconds.
  - Trees bend from the trunk to the top, branches sway, and every leaf cluster hangs on its own twig (pivot), swinging and rippling. Heavy trees lag behind a gust, thin ones react at once, conifers bend only near the top. Shrubs bend like heavy cloth.
  - Every grass blade is drawn on its own and bends in the gusts, with brighter bands sweeping across the meadow. Leaves or petals are torn off the crowns and carried by the same wind. Clouds slowly drift across the sky and the sun rays gently breathe.
  - The scene is really painted to the left of, above and below the frame (more meadow, trees, sky and clouds), with no mirroring, repeating or stretching, so a portrait monitor next to the landscape one shows the landscape continuing.
  - Sharp at 1080p, 2K and 4K: tree layers are exported at a higher resolution with mipmaps, and the grass is vector-drawn. No haze or blur over the foreground.
- **The 3D scene G key action goes backwards too.** The action is now called *3D scene: forward / back*: one press switches to the next scene, two quick presses go back to the previous one.

## v2.33.0
- **Anime scenes across two monitors and on a vertical (pivot) monitor.** Great tree in blossom, Great tree in autumn, Autumn sunset, Spring with an old pine and Autumn hillside now render correctly when the scene is placed on the horizontal 2K monitor and the vertical monitor shows its continuation to full height. There are no more vertical streaks above the picture: the top edge of the sky (with clouds) blends softly into clear sky that darkens slightly upwards, and a crown that touches the top of the picture fades out briefly instead of being cut straight. Below the picture the ground continues as grass without mirrored "kaleidoscope" patterns and darkens slightly towards the bottom, like a foreground in shade. Neon falls was already adapted and is unchanged.
- **3D render resolution: 1080p, 2K and 4K.** In *Wallpaper* → *Resolution*, next to 100 %, 75 % and 50 %, there are now 1080p, 2K (1440p) and 4K (2160p). The resolution refers to the height of the main screen: the scene is drawn at that size and stretched across the screens, and the other screens are drawn at the same ratio. 1080p saves the graphics card, while 4K on 2K monitors gives smoother edges (supersampling) at a higher GPU load. In the log, the line *Pozadina: scena … crtanje W×H za zaslon …* shows the actual drawing size.

## v2.32.0
- **Five new anime-style 3D scenes: Great tree in blossom, Great tree in autumn, Autumn sunset, Spring with an old pine and Autumn hillside.** Each scene has one main tree with the landscape painted behind it: a meadow with grass and flowers, a fence or a path, a mixed forest of broadleaf trees and conifers in light haze, and a sky with clouds. The tree is a separate layer and sways in the wind, more towards the top of the crown, while the trunk stays still at the ground. The grass in the foreground bends, and gentle gusts of wind cross the meadow. Petals or autumn leaves fall from the crown, and bright motes float in the air. The foreground stays sharp, with no haze or blur over the tree and the grass. The loop lasts 8 seconds with no visible seam. The scenes continue on wide screens, and on a vertical screen the ground extends downwards.

## v2.31.0
- **New 3D scene: Neon waterfall.** Green and lime laser lines fall down a wall in the distance, curve at the bottom and rush along the floor towards you, with trails of glowing dots flowing between them. The lines are at different distances, so the movement shows real depth, and the middle of the waterfall stays dark. The waterfall behaves like water: its density changes as surges and thinner stretches travel down the wall, over the bend and along the floor. The loop lasts 20 seconds with no visible seam. The scene extends across wide screens, and on a vertical screen the wall continues to the top. Colours follow the effect, as in the other scenes.

## v2.30.0
- **On-screen display for banks M1–M3.** When you press M1, M2 or M3 on the keyboard (or a mouse button with *SVITAC: next bank*), a caption at the bottom centre of the main screen shows the active bank and the list of command names on G1–G5 of that bank (macro or action name, one key per line; an empty key shows a dash). Handy when the M1–M3 lamps are turned off.

## v2.29.0
- **Home Assistant lamps on the device G key.** Every lamp that follows SVITAC is now a separate device in the *Device: select and turn off* action. When selected, the lamp flashes briefly: if it supports Home Assistant's built-in "flash", that is used. Otherwise a lamp that is on drops to 15 % brightness and comes back (a lamp without brightness turns off and on), and a lamp that is off turns on briefly and off again. The state is read before the flash and restored after it. Because of the cloud (Tuya) the flash comes about a second late.
- Two quick presses really turn the lamp off (`light.turn_off`) or on (`light.turn_on`). A lamp that is off gets no effect colours, stays off after SVITAC restarts, and is not turned on when the program exits. Once on, it follows the effect again. Log lines: `HA: … odabrana, bljesak …`.

## v2.28.0
- **On-screen display for G keys.** When a G key changes the effect, palette, 3D scene, device or brightness, a caption showing what is now active appears for two seconds at the bottom centre of the main screen, instead of a Windows notification. For effect and palette it shows the effect name, the palette name and a colour bar. For a scene its name and number. For a device its name, whether it is on or off and what two quick presses will do. For brightness the percentage and a bar. The caption doesn't take focus, clicks pass through it, and it fades out.

## v2.27.0
- **Actions for G keys.** In the macro editor (*Macros* page) the new *Key does:* menu sets whether a key runs a normal macro or controls SVITAC. The same works for mouse buttons with their own macro.
  - *Next effect*: each press switches to the next effect; after the last one it starts over.
  - *Next colour palette*: each press colours the running effect with the next palette (built-in, then your own), in a loop.
  - *Next 3D scene*: each press switches to the next generated 3D wallpaper scene, in a loop. If the wallpaper is off, the first press turns it on.
  - *Device: select and turn off*: one press selects the next connected device (keyboard, mouse, ASRock, memory, each WLED and each other RGB device separately) and it breathes twice quickly, even when off, then returns to its state. Two quick presses turn the selected device off or on. After an 8-second pause the first press just shows the selected device again.
  - *Brightness: up / down*: one press raises brightness by 10 %, two quick presses lower it by 10 % (minimum 5 %).
  - Two presses within 350 ms count as a double press, so a single press for device and brightness runs after that short delay. Actions are logged as `G tipke:`.

## v2.26.0
- **New 3D scenes: Samurai beneath Fuji, Samurai and cherry tree and Samurai and mountain range.** Scenes in the style of samurai films, composed by the photographic rule of thirds. A black samurai with a conical kasa hat stands at the edge of a rice field, in profile, facing a large setting sun, with a katana and a wakizashi in his belt. Behind him is Mount Fuji in mist. The first scene is dominated by bright red and black. The second has a yellow sun in an orange sky, the samurai is seated, and next to him is a bonsai-shaped cherry tree with red blossoms and a branch above him. The third is like the second, but the sun sets between the peaks of a mountain range fading into haze. The rice sways in waves of wind, mist drifts, the sun gently breathes, the hat ribbons flutter, and embers and petals float in the air. The loop lasts 6 seconds without a visible seam, and the scenes continue on wide and portrait screens.

## v2.25.0
- **3D scene across a landscape and a portrait screen at full height.** With *One video across all screens*, the scene is now placed on the main (landscape) screen exactly as on a single screen, and the other screens show its continuation to the left, right, above and below. The layout is read from the Windows display settings (actual screen positions), so a portrait screen next to a landscape one is filled at full height, with no black bars. Before, the whole scene was fitted to the rectangle around all screens, so it was too zoomed in on the landscape screen, and when shrunk, empty bars remained on the portrait one. Scenes were refined to continue nicely: *Meadow by the lake* gets grass and flowers to the bottom, *Cat in flowers* a flower field, *Matrix* and *Particles* fall and rise over the full height, and graffiti spread over the whole wall. The picture on the landscape screen stays the same. The behaviour can be turned off with the *Scene fits the main screen, other screens extend it to full height* checkbox.
- **Black hole without zig-zag lines and spikes.** Thin stepped lines across the lower part of the ring are gone (neighbouring pixels of the precomputed table hit different parts of the disk and their average gave a point in between), and two small sharp spikes were removed from the edge of the shadow.

## v2.24.0
- **New 3D scenes: Meadow by the lake and Meadow by the lake (sunset).** A landscape in the style of anime open-world games: snowy mountains with blue shadows, forests, a lake, a big tree and a meadow full of flowers. The scene is original, with no characters or places from existing games. The graphics card draws live the lake mirroring the mountains and sky, with ripples and sun glints. The crown sways, cloud shadows glide over the land and sunbeams fall through the leaves. Grass blades and flowers sway in the wind, gusts travel across the meadow, and petals, glowing pollen, dandelion fluff and a flock of birds drift through the air. The loop lasts 8 seconds with no visible seam. The sunset version has the sun setting between the mountains, a pink-violet sky, orange cloud edges and a golden sun path on the water.

## v2.23.0
- **Six new 3D wallpaper scenes** (at the end of the list under *Generated 3D scene*): *Paper waves* (layered paper-like waves in a colour gradient), *Pixel-art lake* (mountains, a cabin with lit windows, clouds, stars, fireflies and a shimmering reflection in the lake), *Galaxy* (a slowly turning spiral galaxy, nebula and stars), *Synthwave city* (striped retro sun, neon mountains and a grid sliding towards you), *Black hole* (a disk spinning around a black hole; light paths through curved space are precomputed, so the arcs above and below the hole are visible) and *Winter cabin* (snow falling in three layers, chimney smoke, glints on the snow). All are drawn live by the graphics card, extend on wide screens, and follow the effect colours.
- **Scene size.** A new *Scene size* slider (25–200 %) shrinks or enlarges the whole scene around the centre of the screen, e.g. so that *Spider (neon)* or *Lion (neon)* fits on the screen. It changes live.

## v2.22.1
- **Aurora: real constellations.** The stars are no longer squares in rows. They are now round, sized and brightened by magnitude like on star charts. The sky shows real constellations (Ursa Major, Cassiopeia, Cygnus, Lyra, Orion, Leo and the Pleiades), surrounded by randomly scattered fainter stars, on wide screens too. The brightest ones have a soft glow and twinkle gently.

## v2.22.0
- **3D scene speed.** Under *Generated 3D scene* there is a new *Scene speed* slider (25–300 %) that speeds up or slows down the whole animation. It changes live, without restarting the wallpaper.
- **Shift the scene left–right.** The *Shift left–right* slider (−100 to +100 %) moves the whole scene, so on a wallpaper spanning two screens the main figure (e.g. *Cat (neon)*, *Lion (neon)*, *Cat among flowers*) can sit on the vertical screen. The scene keeps extending on the other side, as on wide screens.
- **Aurora: tiny stars.** The stars on *Aurora* are now a single screen pixel each (previously larger squares); there are more of them and they twinkle gently.
- **Matrix: letter size and density.** With *Matrix* selected, *Letter size* (30–150 %) and *Density* (20–150 %) sliders appear below the scene choice. By default the letters are smaller (60 %) and there are fewer columns (55 %) than in v2.21.0.

## v2.21.0
- **Generated 3D scenes as desktop wallpaper.** The *Video wallpaper* page has a new choice *Source: Video or animated GIF / Generated 3D scene*. The graphics card draws the scene live (Direct3D 11), at full screen resolution, across all screens or on each one separately; on wide screens the scene extends left and right instead of stretching. Colours follow the SVITAC effect just like with video (hue, saturation, brightness, contrast, tint), and *Waves (bass pulse)* also follows the bass while the *Bass pulse* effect runs.
  - **21 scenes:** Neon shapes (3D tori), Molecules (network), Matrix, Dog – psychedelic, Dog – graffiti, Cat – graffiti, Star waterfall, Cat among flowers, Rainy street (dark), Rainy street, Neon city (waterfront), Glitch spider, Glitch elephant, Neon city, Cat (neon), Lion (neon), Spider (neon), Plasma, Waves (bass pulse), Particles and Aurora.
  - *Frames per second* (60 or 30) and *Resolution* (100, 75 or 50 %) save the graphics card. The scene pauses just like the video (full-screen game, lights off).
  - *Scene display: Directly on the graphics card* (default, own swap chain) or *Compatible*, if the scene stays black: the frame is then copied into a WPF image, slower but the same way as video.
  - In `log.txt`: `Pozadina: scena "…" na … – <graphics card>, izravni prikaz, crtanje …×… za zaslon …×…, do 60 sl/s.`
- **Animated GIF as wallpaper.** Besides video you can now pick an animated GIF. It loops with the frame timing from the file and has all the same options as video: display (fill, stretch, fit, manual), colours following the effect (the main colour is read from the frames) and pausing. Very large GIFs skip frames so they don't take too much memory. In `log.txt`: `Pozadina: GIF otvoren na …`.
- **The video wallpaper no longer blinks when the video starts over.** Previously the video was rewound at the end, which made the picture flicker or go black for a moment. Now the wallpaper keeps a second copy of the same video paused on its first frame, which takes over just before the end without rewinding. The old copy quietly rewinds for the next loop.
- `log.txt` shows `Pozadina: petlja … – preuzeo drugi primjerak videa.` for the first three loops.

## v2.20.2
- **The video wallpaper no longer stalls every few seconds.** The cause was video colour detection (for *Follow effect colours*): every 1.5 s SVITAC rendered the visible video's frame in software on the same thread that plays the video, freezing the picture for a moment. Now the video colour is read **once** per video, on a separate thread with its own copy of the video (a frame roughly every 2 s across the whole video), and the wallpaper only looks up the finished table during playback. The hue shift still follows the video's colour over time.
- `log.txt` shows when the analysis is done (`Pozadina: boja videa očitana iz …`).

## v2.20.1
- **Google Home: warning when the network adapter has no IPv6.** Google Home speakers reach Matter devices only over IPv6. If the computer's real adapter (e.g. *Ethernet*) has no IPv6, the phone pairs SVITAC over IPv4, but it then shows as “offline” in Google Home. The *Google Home* page now reports this and explains how to turn IPv6 on.
- On the *Google Home* page you can pick the **network adapter** the bridge runs on (default: all). Useful when virtual adapters (Hyper-V, WSL, VirtualBox, VPN) confuse Google Home.
- When the bridge starts, `log.txt` lists all network adapters with their IPv4 and IPv6 addresses (`Matter: adapter …`).

## v2.20.0
- **More colours on five more effects.** *Bass pulse*, *Starry sky*, *Static* and *Breathing* now have the same *Colours used* selector as *Rainbow wave* (2, 4, 6 or 8 colours), so a palette gives them all its colours.
  - ***Bass pulse***: bass beats cycle through all selected colours (before: only Colour 1 and Colour 2 alternating). *Bass sensitivity* and the beat detection from v2.17.0 stay the same.
  - ***Starry sky***: each star lights up in one of the selected colours. The default is four colours (white, light blue, warm yellow and violet), also for existing settings.
  - ***Static*** and ***Breathing***: the selector also has **1** colour, which is the default (as before). With more colours the keyboard gets a blend of all colours in the direction chosen under *Wave direction* (→, ←, ↓, ↑ or from the centre); with *Breathing* the whole blend breathes. Keys painted with the brush keep their colour. With one colour selected, a palette sets only Colour 1 (the palette's most vivid colour) and the direction is disabled.
- ***Rain / Matrix*: background from the palette.** When the effect gets a palette, *Background* takes the palette's darkest colour. If a palette was already selected and the background is black, it is set the next time the effect is opened. The background can still be changed by hand.
- A colour from Google Home (Matter) still paints all keys with one colour, without a blend.

## v2.19.0
- **3D view of the layout canvas.** *Lighting → Device layout* has a new switch *Canvas view: 2D / 3D* (saved in settings; 2D stays the default). In 3D the canvas is a real scene: the PC case on the desk, devices on the case sides, the WLED strip around the desk edge, and the keyboard and mouse on the desk, all in live effect colours.
  - **Case:** width, height and depth (mm) and rotation; dragging a case side moves it on the desk. The six sides (*Front, Back, Left, Right, Top, Bottom*) are picked by clicking or from the *Side* list.
  - **Devices on a side:** fan, LED strip, RAM, motherboard LED and graphics card. They are added to the selected side, dragged along it, and have a length and a 90° turn. Each is bound to a real device (ASRock header, RAM module, WLED, ASUS/MSI/Corsair/Razer) and a range of its LEDs (*From LED*, *Count*), so several fans chained on one ARGB header can be placed separately. Fan lights face the inside of the case.
  - **Desk:** width and depth; the WLED strip runs around the desk edge (a strip with sections keeps its sides). Keyboard and mouse are dragged on the desk.
  - **View:** left-drag on empty space orbits in all directions, the wheel zooms, right-drag pans; *Reset view* and changing the desk size fit the whole desk.
  - **Effects follow the space:** in 3D the effects colour each LED by its real position (seen at an angle from above and in front, like the user at the desk), so a wave crosses the case, desk, keyboard and mouse in the order they stand. Keyboard rows stay the same.
  - The first time 3D is switched on, connected devices get places automatically (RAM on the right side, ring-shaped headers as front fans, others as strips); *Add devices not in the scene* repeats this for new devices.
  - Drawn by the app itself (no extra components, no internet). `log.txt` shows `Raspored: 3D prikaz` / `Raspored: 2D prikaz` when the view changes.

## v2.18.0
- **A WLED strip around the desk can be stretched with the mouse.** On *Lighting → Device layout*, with *Move devices on the picture with the mouse* on, the frame of a WLED strip laid out as a rectangle (sections) has handles on its corners and side midpoints. Dragging a handle changes width and height independently, so the frame can surround the keyboard, mouse and all other devices like the real strip around the desk. The LEDs are spread along the new shape and effects (wave, scanner …) follow the new frame. Width and height are saved in the layout.
  - The frame is now drawn below the keyboard and other devices and is grabbed (to move it) only by the strip itself, so devices inside the frame can still be clicked and dragged.
  - Changing *Size* for a WLED frame returns it to the proportional shape (cancels the stretch).
- **Confirmation for *Reset default layout*.** The button no longer wipes the layout with one click; it asks first (default answer *No*).

## v2.17.0
- **Bass pulse reacts to bass again.** A hit is no longer looked for on a logarithmic (dB) scale, where a real kick drum rarely crossed the threshold, but on the signal itself: the sound goes through a low-pass filter (~150 Hz) and a hit is a sudden rise of bass energy above the average of the last ~1.2 s. Detection runs on every audio sample rather than per frame, so short hits are not missed and it does not depend on volume.
  - New **Bass sensitivity** slider (1–100, default 50) below the effect colours: higher = flashes on weaker hits too.
  - Music without bass (only highs, noise) no longer triggers flashes; at least 180 ms pass between two flashes.
- **Sound (VU meter): vertical direction.** The *Sound (VU meter)* effect now has a direction: ↑ = the level rises from the bottom, ↓ = from the top, others = horizontal from the centre to the edges as before. The left half of the keyboard is the left channel, the right half the right channel.
- **Choice of sound output for audio effects.** *Settings → General* has a new *Sound for audio effects* list: *Windows default output* (as before) or a specific device (speakers, headphones …). Sound (VU meter), Spectrum and Bass pulse then listen to that device even when it is not the Windows default. Inputs are listed too (*Input: …*, e.g. Voicemeeter Out B1), because some virtual outputs (e.g. Voicemeeter VAIO) give only silence for capture even though VU works; the log then says `Zvuk: stižu samo nule …`. If the selected device is not connected, the default output is used. The `log.txt` line `Zvuk (loopback): "<device>" …` shows which device is being listened to.
- **Sound diagnostics.** For Spectrum and Bass pulse, `log.txt` gets a line every 30 s: `Zvuk: … paketa (… tihih), … uzoraka, vrh … dBFS, bas …, udaraca basa …`, and an error while drawing an effect is written as `Efekt …` (it used to be invisible).

## v2.16.0
- **Google Home / Matter: colour palettes.** On the *Google Home* page, in the *Effects in Google Home* box, there is a new *Colour palettes* list with an *Add palette* button. Each palette in the list is a separate switch in Google Home and Home Assistant: turned on, it colours the effect that is currently running with that palette (the same as clicking a palette on the *Lighting* page). So “turn on Matrix” and then “turn on Forest” gives Matrix in the Forest palette. Defaults: Šuma, Ocean, Vatra paleta, Cyberpunk, Polarna svjetlost (rename them as you like); your own palettes can be added too.
  - Every effect in the list can now also have a palette. Such a switch (e.g. “Matrix forest”) turns on the effect in that palette with one command. The same effect can be in the list several times with different palettes.
  - A palette switch shows whether that palette is currently on the effect; an effect-with-palette switch is on only while the effect runs in that palette.
  - Switch names (effects and palettes) must be different; a row with a name that already exists is skipped. The name shown in Google Home and Home Assistant is cut to 32 bytes (a Matter limit).
  - Existing effect switches keep the same Matter device, so they don't need to be added to Home Assistant again.
  - `log.txt` contains the lines `Matter: Google Home → paleta …` and `Matter: paleta … primijenjena na efekt …`.

## v2.15.0
- **WLED strip around a desk: sections.** On the *WLED* page every device has a checkbox *The strip is laid out as a rectangle (e.g. around a desk) – split it into sections* and a *Sections…* button. In the dialog the sections are entered in order along the strip, starting from the first LED: which side it runs along (top, right, bottom, left, or *Skip* for LEDs that shouldn't light up, e.g. a cable or a corner), how many LEDs it has and which direction it goes.
  - *Fill 4 sides* builds all four sides at once, starting from the chosen side, clockwise or anticlockwise; then you only correct the number of LEDs per side.
  - The preview in the dialog draws the desk with LEDs in the colour of each section, a direction arrow and a mark for the first LED.
  - *Show sections on the strip* also colours each section on the real strip (the first LED of a section is white), so it's easy to see where each one starts.
  - On the *Lighting* page such a strip is a rectangle and the zones are on their own sides, so wave, scanner and other effects that move left-right or up-down follow the shape of the desk. The device can still be moved with the mouse, and *Size* in the *Device layout* sets the width of the rectangle.
  - Zones in effects are split across sections in proportion to the number of LEDs, so colours don't spill around the corners.
  - `log.txt` contains the lines `WLED: "…" sekcije: …` and `WLED: … provjera sekcija na traci …`.

## v2.14.0
- **New *Google Home* page: SVITAC as a Matter device.** A small bridge (matter.js) runs alongside SVITAC and presents itself to Google Home over Wi-Fi, without Home Assistant. It works with Google Home speakers and displays that are Matter hubs (including the Google Home Mini).
  - **A colour light "Svitac":** turning all lighting on and off (same as *Turn off lighting* in the tray), profile brightness and colour. A colour from Google Home temporarily paints all devices in one colour; as soon as you change the effect, colour or profile in SVITAC, the profile's effect comes back (or click *Restore profile effect*).
  - **Effects as switches:** each selected effect is a separate device in Google Home ("Hey Google, turn on Vatra"). Turning a switch on sets the profile to that effect (the others turn off by themselves), turning it off brings back the previous effect. The list and names are chosen on the page (default: Rainbow, Breathing, Colour cycle, Fire, Aurora, Spectrum).
  - Google Home shows the real state of SVITAC: when you change the effect or brightness, or turn off the lighting in SVITAC, it shows in the app too.
  - **Pairing:** a QR code and a manual code on the page. The code is random and is created the first time the feature is turned on; *New pairing…* removes all pairings and gives a new code. The *Allow in firewall* button adds a rule for the bridge (private networks).
  - A test Matter device in the Google Home Developer Console needs a Matter integration with Vendor ID 0xFFF1 and Product ID 0x8000 (with the same Google account as in the Google Home app).
  - Names and descriptions on the new page are translated into all six languages.
  - The bridge is embedded in SVITAC.exe and is unpacked to `%LOCALAPPDATA%\SVITAC\matter` on first launch. If it crashes, SVITAC restarts it by itself.
  - `log.txt` contains `Matter: …` lines (commands from Google Home, state sent to Google Home, pairings, bridge errors). For more detail turn on *Detailed bridge log*.
- The *Turn off lighting* checkbox in the tray also follows turning off from Google Home.

## v2.13.2
- **The *Wallpaper* page scrolls:** when the SVITAC window is smaller, there is a scroll bar on the right in the style of the selected theme (HUD, Glass, Graphite, Aurora, Studio), so all tiles down to the bottom can be seen. It also scrolls with the mouse wheel.

## v2.13.1
- **The video wallpaper is now visible on Windows 11 24H2.** On 24H2 Explorer no longer has a separate window behind the icons, and Progman has no window image of its own, so the video was drawn but not visible. Now the video is in a (layered) layer inside Progman, right below the icons and above Explorer's desktop image. SVITAC checks every second that the layer stays in that place.
- In *Power saving and embedding* → *Embedding in the desktop*: *Automatic* on 24H2 now picks the layer in Progman; *Behind icons (WorkerW)* is the old method.
- SVITAC now has a manifest declaring support for Windows 8, 10 and 11 (needed for layers as child windows).
- For every wallpaper window, `log.txt` shows its position, whether it is visible and whether it is right below the icons (`Pozadina: prozor …`).

## v2.13.0
- **New *Wallpaper* page: a video as the desktop wallpaper**, behind the icons, like in Lively or Wallpaper Engine.
  - **One video across all screens** (the same video and effect stretch from one screen to the next) or **each screen separately**, optionally with its own video for each screen or no wallpaper on some screen.
  - Video display: *Fill* (crops edges), *Stretch*, *Whole video* (black bars) or *Manual* (zoom up to 400 % and shift left–right and up–down). Useful when the screens are not the same size or not aligned.
  - **The video's colours follow the selected effect live:** the hue rotates so that the main colour of the video (SVITAC detects it by itself, or you pick it) becomes the effect colour, saturation follows how colourful the effect is, brightness follows the effect's brightness (e.g. *Breathing* breathes through the wallpaper too), and contrast its variety. The strength of the tracking is adjustable, and each property can be turned off.
  - **Tinting with the effect colour** and manual adjustments (hue, saturation, brightness, contrast).
  - All adjustments are done by a pixel shader on the graphics card; the video is not re-encoded and has no sound.
  - **Pause** while a game or app is full screen (optionally also when a window is maximised) and when the monitors or all lighting turn off. When one video spans all screens the whole thing pauses, and when each screen is separate, only that screen does.
  - The wallpaper re-embeds itself after Explorer restarts and after a change of screens or resolution. When it is turned off (or SVITAC is closed), the normal desktop picture comes back.
  - If the video isn't visible, a different embedding method can be chosen in *Power saving and embedding* (for Windows 11 24H2). `log.txt` contains `Pozadina: …` lines.
- Names and descriptions on the new page are translated into all six languages.

## v2.12.1
- **SVITAC can no longer be opened more than once.** If it is already running, a new launch (shortcut, exe, taskbar icon) doesn't create a new instance; it opens and brings the existing window to the front and then simply exits.
  - The protection now also works when one instance runs as administrator (e.g. after a restart for the fans) and the other is started normally. Before, the two couldn't coordinate.
  - The existing instance's window now really comes to the foreground instead of just flashing on the taskbar.
- **A click, double click or several quick clicks on the tray icon** always open just one window.
- If the process doesn't end within 10 seconds after *Exit*, it terminates itself, so no SVITAC "ghost" without a tray icon is left in the background.
- `log.txt` shows every second launch (`Drugo pokretanje SVITCA …`) and a warning if another SVITAC process is already running alongside SVITAC.

## v2.12.0
- **Effects are grouped into categories**, like colour palettes. Above the tiles in the *Effect* card there are chips: *All*, *Basic*, *Motion*, *Typing*, *Sound and screen*, *Nature*, *Games* and *Useful*.
  - *Basic:* Static, Breathing, Colour cycle, Gradient, Picture, Off
  - *Motion:* Rainbow wave, Spiral, Radial, Scanner, Plasma, Mosaic, Heart, Spinner
  - *Typing:* Reaction, Ripples, Heatmap
  - *Sound and screen:* Sound (VU), Spectrum, Bass pulse, Screen
  - *Nature:* Stars, Rain, Fire, Lightning, Aurora, Fireworks
  - *Games:* Snake, Life, Devourer
  - *Useful:* Timer, Temperature, Text
- The effect grid is two rows tall, so the *Effect* card is much shorter. *All* contains every effect, and the grid scrolls with the wheel to the selected effect.
- When you change profile or bank and the effect isn't in the selected category, the chip for its category is selected automatically.
- The chips look like the palette chips in every theme (HUD, Glass, Graphite, Aurora, Studio). Category names are translated into all six languages.

## v2.11.5
- **Home Assistant lamps that were off now come on in warm white the next time:** while SVITAC is on, HA doesn't know the colour of a lamp that is off, and the lamp remembers the last colour it got (the theme colour). So on exit (with *restore state*) SVITAC first briefly sets it to the warm white from the *warm white* setting (default 2200 K) and then turns it off. The lamp stays off, and the next time you turn it on with a switch or from the app it lights up in warm white instead of the theme colour. Lamps that were on still get exactly the state they had before SVITAC.

## v2.11.4
- **Restoring Home Assistant lamps to the state before SVITAC:** the order is now always the same:
  1. SVITAC opens and reads the state of all lamps that follow the theme (on/off, brightness, white temperature or colour).
  2. It remembers that state.
  3. Only then do the lamps get the theme colours. Until the state has been read, SVITAC sends the lamps nothing.
  4. When SVITAC shuts down, the lamps get the remembered state, and then SVITAC closes.
- The state is read afresh on every launch. The old saved state from the previous launch is no longer used, because it could have been the theme colour from last time.
- `log.txt` shows what was remembered (`HA: … početno stanje pri pokretanju …`) and what was restored (`HA: izlaz …`).

## v2.11.3
- **Home Assistant lamps reliably return to their initial state:**
  - The lamp state from before SVITAC is saved to the settings as soon as it is remembered, and stays saved until SVITAC actually restores it. After a crash or a PC shutdown SVITAC no longer replaces it with the theme colours from last time, but restores the real initial state on the next exit.
  - On exit SVITAC first stops sending colours and waits for calls already on their way (so they don't reach HA after the restore), and then waits up to 6 s per lamp for the restore (previously ~3 s). The lamp is remembered for restoring even when the call times out.
  - When Windows shuts down or you sign out, SVITAC exits cleanly and restores the lamps (and the other devices).
- **New option on exit: *warm white*.** Lamps are set to the chosen white temperature (default 2200 K) and brightness (default 100 %), regardless of the remembered state. The same happens when you untick a lamp. Lamps without white temperature are simply turned on.
- On exit `log.txt` shows how many lamps there are to restore and what each one got (`HA: izlaz …`).

## v2.11.2
- **The M1–M3 lights can be turned off:** a new checkbox in Settings, *Turn off the M1–M3 lights on the keyboard*. The bank still works normally (it shows in the status bar and on the Macros card), only the lights don't light up. MR lights up only while a macro is being recorded from the keyboard. These lights are not RGB, so their colour can't be changed.

## v2.11.1
- **Scrolling text:** the letters are thin again. A font choice has been added to the Effect colours (*Tall thin 3×6* is the default, *Classic 3×5*, *Wide thin 4×6* and *Bold 4×6*) and a *Letter spacing* slider (0–6 empty columns, default 1).

## v2.11.0
- **New Picture effect (pixel art):** every key is one pixel of a 23 × 6 pixel picture. The picture is chosen in the Effect colours: *Firefly* (a firefly over a meadow), *Sunset at sea*, *Chessboard*, *Mountains under the moon*, *Cat*, *Underwater*, *Rocket* and *Rainbow over the clouds*. Some pictures have a little motion (stars twinkle, the firefly's tail breathes, the rocket's flame flickers, the cat blinks); Speed changes how fast. The mouse, strips and memory take the pixel from the same place in the picture.
- **Scrolling text** now runs across all 6 rows of the keyboard (from the F keys to the space bar). The letters are 6 pixels tall, bold and more widely spaced.
- The keyboard grid (for text, snake, game of life and devourer) no longer makes separate rows out of tall keys (Enter, + and Enter on the numpad) or the round media keys, so there are exactly 6 rows.

## v2.10.0
- **12 new effects** on the Lighting card (there are now 32):
  - **Aurora:** curtains of light slowly ripple across the keyboard; colours from the palette (up to 8).
  - **Plasma:** soft blobs of colour merge and split like in a lava lamp; rainbow or your own colours.
  - **Heartbeat:** a double pulse travels from the centre to the edges; Speed 50 = 60 beats per minute.
  - **Fireworks:** rockets launch from the bottom and burst into sparks that fall and fade.
  - **Typing heatmap:** keys you press more often turn warmer colours and cool down over time.
  - **Timer (Pomodoro):** the keyboard fills from left to right over the set time (Speed = minutes, 25 = 25 min) and flashes three times at the end.
  - **Spinner:** the left side flashes twice in Colour 1, then the right side twice in Colour 2.
  - **Snake:** a snake crawls over the keys by itself, chases an apple and grows.
  - **Game of life:** Conway's rules, every key is one cell.
  - **System temperature:** the colour follows the CPU temperature (40–90 °C, from the Fans module), and the top row shows the load. If the Fans module is off, the colour follows the CPU load.
  - **Scrolling text:** the entered text (the *Text* field in the Effect colours) travels from right to left, with letters five key rows tall. Letters A–Ž (including Č, Ć, Š, Ž, Đ), digits and basic symbols are supported.
  - **Devourer:** a glowing creature eats the dots on the keys row by row; four big orbs make the keyboard flash, and when it has eaten everything, the dots grow back.
- The other devices (mouse, strips, memory) follow the new effects as before. Snake, game of life and text are drawn only on the keyboard, and the other devices then light up in the background colour.

## v2.9.1
- **Settings no longer jump back to the top by themselves** while you scroll them (in all styles). The page stays in place when the window is activated again, when device status refreshes or when the focused control becomes unavailable. The same applies to the Lighting, Mouse, Lamps and Profiles pages.

## v2.9.0
- **Support for ASUS, MSI, Corsair and Razer** (a new *Settings → Other RGB devices* tile). Each brand is off by default. On the Lighting card the devices are drawn as strips, follow the effects and are moved in the *Device layout*:
  - **ASUS Aura (USB):** motherboard LEDs and ARGB headers, direct mode; the number of LEDs on an ARGB header is set in Settings.
  - **ASUS Aura (SMBus):** ENE chips on the motherboard (0x40, 0x4E, 0x4F) and memory (0x70–0x77). A chip is identified by reading only, and only then are its RGB registers written. The Kingston Fury memory addresses (0x58–0x67) and SPD (0x50–0x57) are left alone; writing to SPD is blocked in the SMBus layer itself.
  - **MSI Mystic Light (USB):** the whole motherboard gets one colour from the effect; on exit the state from before the program is restored. Nothing is saved to the motherboard's permanent memory.
  - **Corsair Lighting Node Pro / Core and Commander Pro:** ARGB channels in software mode, the number of LEDs per channel is set in Settings.
  - **Razer Chroma:** colours row by row (custom frame) for known keyboards, mice, mouse mats and the ARGB controller; the transaction ID is detected automatically.
- **Startup protection:** if devices were already configured, nothing is scanned at startup; only the saved devices are connected (an SMBus device only at its saved address). Only an enabled brand with no saved device at all is scanned, and only over USB (this can be turned off).
- **A *Scan for new devices* module** in Settings: you choose what gets scanned (ASRock, Kingston Fury, WLED, ASUS USB, ASUS SMBus, MSI, Corsair, Razer), and the result is written below it and to the log. Found devices are saved; each one can be disabled or *Forgotten*.
- The new devices also have an *Other RGB* item in the tray icon menu (excluding them from effects) and a button in the quick selection.
- This support is based on the public work of the OpenRGB and OpenRazer projects and **has not been tested on real devices**. Log lines start with "ASUS:", "MSI:", "Corsair:", "Razer:" and "RGB:".

## v2.8.2
- **A module with a damaged signature:** if a memory RGB chip is missing part of its "FURY" signature (e.g. it reads "·U·Y"), and all the other factory registers (0x05–0x06 and 0x10–0x1F) are the same as on a confirmed module in the same kit, SVITAC now accepts it and controls it like the others. Until now such a module stayed dark, even though Kingston FURY CTRL lights it up. The signature is not repaired and nothing is written to SPD. The log says "prihvaćen unatoč oštećenom potpisu" (accepted despite a damaged signature).

## v2.8.1
- **Snapshot of the memory RGB registers:** the memory settings have a new button *Save RGB registers (read only)*. For every memory RGB chip (0x58–0x67) that responds, it reads registers 0x00–0x7F and writes them to the log and to the file `ram-registri-<date>.txt` in the SVITAC folder. Comparing a snapshot taken while all modules are lit with one taken when a module goes dark shows what needs to be written to bring the module back. Nothing is written, and SPD (0x50–0x57) isn't even read.

## v2.8.0
- **Four new interface styles**, besides the existing HUD. They are chosen in *Settings → General → Appearance*, and the window immediately rebuilds itself in the new style (the setting is remembered):
  - **Glass:** the Windows 11 look, rounded cards, calm colours and a side menu with a thin marker for the selected page.
  - **Graphite:** a narrow bar with icons only (page name in a tooltip), devices as status dots and an amber accent, leaving more room for the keyboard, curves and macros.
  - **Aurora:** a pill-shaped menu at the top, devices as chips below the title and large rounded tiles. The header has a calm glow in two palette colours of the current effect: it doesn't change while the effect runs, only when you choose a different palette or colours.
  - **Studio:** a light theme with white cards and a light window title bar; the keyboard and devices stay on a dark stage so the LEDs are visible.
- Drop-downs, sliders, effect, palette, macro and fan tiles, knobs, the tray menu and dialogs all follow the style.

## v2.7.1
- **Reviving a dark RAM module:** the memory settings have a new button *Revive dark module*. SVITAC releases the memory and searches for the modules again with more attempts and longer waits, so it also takes over a module that didn't respond in time on the first connection. It copies the stored appearance (mode, brightness and colour) from a lit module to that module, so it doesn't stay black even when SVITAC releases the memory. Writes go only to the RGB chip (0x58–0x67), never to SPD (0x50–0x57).
- **More reliable memory connection:** every module that responds on SMBus is probed up to 4 times instead of once. Addresses that respond but don't confirm the "FURY" signature are written to the log and shown in the memory status, and nothing is written to them.
- The previous memory mode and brightness are taken from a module that is lit, not always from the first one, so a dark module no longer makes the others "remember" black.

## v2.7.0
- **Redesigned Macros page:** it is split into tiles by device. At the top are the *Keyboard · G815* tile (bank M1–M3 and G1–G5) and the *Mouse · G502 X PLUS* tile (mouse buttons), below them a recording bar (*Record*, *Record delays*, *Test*), and below that a large *Macro contents* panel with the name, mode and steps of the selected macro. Steps are larger and numbered, and the step buttons are in a bar above the list.
- **Mouse button macros:** every mouse button (except left and right) has its own macro, independent of the bank, edited with the same tools as the G keys (recording, text, HTTP, program…). On the *Mouse* page a button is assigned the new action *SVITAC: this button's macro* (or with the *Assign to button on the Mouse page* button on the tile), and after *Apply* the mouse sends F13–F24 and SVITAC runs the macro. The tile shows whether the button is *active*, *inactive* or runs one of the keyboard's G macros (→ G1…).

## v2.6.0
- **Hiding fans that aren't used:** the *Fans* page has a new option *Hide fans that don't spin (0 rpm)*. It hides channels that haven't spun even once since SVITAC started (empty headers, channels with no reading). A channel marked as the pump and a channel currently being tested are never hidden automatically.
- **Manual hiding:** in the editor for the selected fan, the *Hide in list* checkbox hides that channel regardless of its speed. The *Show hidden (N)* button temporarily shows all hidden channels (with a dashed border and a *hidden* label) so they can be edited or brought back, and *Hide again* hides them again.
- Hiding only changes the display: a hidden channel still runs according to its profile, curve and overheating protection as before.
- **Temperatures in the header:** when the fans are enabled and SVITAC is reading them, the program header (on every page) shows the CPU and GPU temperatures, yellow from 70 °C and red from 85 °C. If the window is narrow, the *Packets* and *Busy* fields are hidden so the temperatures don't cover the title.

## v2.5.4
- **The Lamps page scrolls:** when there are more lamps than fit in the window, the page gets a futuristic scroll bar like the rest of the program (dragging, clicking the track and the mouse wheel), so all lamps can be seen on a smaller screen.
- **Tiles on the Lamps page:** the *Theme colours* tile is tall enough that the bottom edge of the *When SVITAC exits* drop-down isn't cut off. On the *Home Assistant* tile the *Connect* and *Create token in HA* buttons are in a row below the fields, and in a narrow window the address and token move to a new line, so the tile is no longer cut off on the right.
- Rows in the lamp list are taller, so the drop-downs (colour, mode, effect) are fully visible.

## v2.5.3
- **Keyboard name in the tray icon tooltip:** instead of "SVITAC · Default (M1)", the first line now shows the keyboard name (as reported by the keyboard itself) and the bank, e.g. "G815 … (M1)". The profile (macro group) is shown only when a profile other than the default is active.
- **One notification for all connected devices:** when the keyboard, mouse and PC connect at startup, Windows gets one notification listing all connected devices instead of one for each. SVITAC waits until nothing new has connected for ~2.5 s (at most 10 s) and then reports everything at once. If only one device connects, the notification is the same as before.

## v2.5.2
- **Home Assistant lamps skip dark colours:** black and very dark theme colours (e.g. an effect's background) don't light a lamp, so automatic selection, colour cycling and a fixed *Colour N* skip them and take the next bright colour. If all colours are dark, the lamp gets the brightest shade at full brightness.

## v2.5.1
- **Home Assistant lamps without colour:** lamps that only support on/off (or only white light) now follow the theme: while the lighting is on, SVITAC simply turns them on (`light.turn_on` without colour or brightness), and turns them off with the rest of the lighting. They don't take up a colour from the palette, so the other lamps get the same colours as before. `log.txt` says `upali (lampa bez boje)`.
- **Colour cycling on lamps and strips:** each colour lamp has a mode: *static colour*, *cycle theme colours* or *lamp's built-in effect*. With colour cycling the lamp slowly moves through the colours of the current effect. Each colour lasts as long as you set (3–120 s, default 4 s), and each lamp starts from its own colour. It can't go faster because lamps over the cloud respond in about 1 s.
- **Built-in effects:** if Home Assistant reports a list of effects for a lamp (`effect_list`, e.g. a rainbow on an LED strip), the effect is chosen from SVITAC and the lamp runs it itself, smoothly and in multiple colours. On exit the effect the lamp had before SVITAC is restored too. Each lamp's effect list is written to `log.txt` when connecting.

## v2.5.0
- **Lamps from Home Assistant:** a new *Lamps* page. SVITAC connects directly to the Home Assistant REST API (the address, e.g. `http://192.168.8.170:8123`, and a long-lived access token from *Profile → Security*), so nothing needs to be installed in HA. The token is stored encrypted for the Windows user (DPAPI).
- **Lamp list:** SVITAC fetches all `light.*` entities with their name, state and colour support, and you tick which lamps follow the theme.
- **Theme colours:** ticked lamps get the colours of the current effect and profile (static: Colour 1, effects with transitions: all colours in use) and the profile brightness. Each lamp can get a different colour from the effect or a fixed Colour 1–8, with its own brightness in %. Static colours only, no animations.
- **Rate-limited calls:** changes are collected until the colours settle (~0.35 s), and then each lamp gets one `light.turn_on` (`rgb_color` and `brightness_pct`), at most one every 1.5 s. This way sliders and clicking through palettes don't flood HA or the Tuya cloud.
- **Turning off and restoring:** before the first call SVITAC remembers the lamp's state. On exit it returns the lamps to that state (or turns them off, or leaves the last colours, as you choose), and when the monitors or all lighting turn off, it turns them off and later back on. An unticked lamp returns to its state from before SVITAC.
- Home Assistant is also in the tray icon menu (excluding it from effects) and in the sidebar. Everything SVITAC sends is written to `log.txt` tagged `HA:`.

## v2.4.0
- **Support for WLED devices:** a new *WLED* page for LED strips and lamps with a WLED controller (ESP8266/ESP32) on the home network.
- **Automatic discovery:** at startup SVITAC searches for devices via mDNS (`_wled._tcp`), and while a known device doesn't respond, it searches for it again every minute. There is also *Scan network* (checks every address on the local network, for networks where mDNS doesn't get through) and entering an IP address by hand. A device is remembered by its MAC address, so SVITAC finds it even when the router gives it a new address.
- **Follows SVITAC effects:** a WLED strip gets its own place in the picture on the *Lighting* page (it can be moved, rotated and arranged in a circle like the PC outputs), so wave, fire, spectrum and other effects carry over to it too. Colours are sent in real time over UDP (DNRGB, port 21324, up to ~60 FPS). The number of zones in effects is chosen per device (default up to 60), and colours blend between zones across all LEDs.
- **WLED's own effect:** power, brightness, colour, effect, palette, speed and intensity from WLED's list, directly from SVITAC (JSON API). *Open in browser* opens the WLED interface.
- **Turning off:** on exit the device turns off when *Turn off when SVITAC exits* and *Turn off LEDs on exit* are both enabled; otherwise it goes back to its own effect. When the monitors or all lighting turn off, the WLED devices turn off too, and later back on. If SVITAC crashes, WLED returns to its own effect by itself within 2 s.
- WLED can be excluded from effects in the tray icon menu, and its status is also shown in the sidebar. In a short window the devices in the sidebar collapse into a single row.
- Everything SVITAC finds and sends is written to `log.txt` tagged `WLED:`.

## v2.3.2
- **The keyboard reliably turns off on exit:** SVITAC first waits for the effects to really stop, then sends the final frame in several passes (resending keys the keyboard rejected because it was busy), and finally waits for the keyboard's acknowledgement. Only then does it close the connection. Before, the last packets sometimes didn't arrive, so the keyboard stayed in the effect colours.
- **What stays on the keyboard after exit** (*Settings → General*): *off*, *keyboard's onboard profile* (e.g. from G HUB), *single colour*, *colour palette* (a left-to-right gradient, all palettes including your own) or *keyboard's built-in effect* (colour cycle or breathing in the chosen colour, with the cycle duration). The effect is run by the keyboard itself (HID++ 0x8071), so it keeps going even when SVITAC isn't running. If the keyboard doesn't accept it, the chosen colour stays.
- The *Turn off LEDs on exit* checkbox now applies to the mouse, PC and memory. The keyboard has its own option, and old settings carry over (a ticked checkbox means the keyboard is off).

## v2.3.1
- **Fan control:** profiles *BIOS*, *Quiet*, *Normal* and *Full power*. In a profile, each channel on the motherboard can be left to the *BIOS*, have a *fixed* power or a *curve* based on the CPU temperature, the GPU temperature or whichever is hotter. The curve is edited by dragging points, with the current temperature and power shown.
- **Safe for water cooling:** in the Quiet and Normal profiles SVITAC takes over only the channels that have a mode set. A channel marked as the *pump* never goes below 60 %, and the others never below 20 %. Without a temperature reading the curve gives 100 %.
- **Protection:** when the CPU reaches the set temperature (default 90 °C, GPU 5 °C higher), all controlled channels go to 100 %. On exit, sleep and program crashes, the channels are handed back to the BIOS with its settings (SmartFan), and SVITAC takes them over again after wake-up.
- **Channel test:** the selected channel runs at 100 % for 4 s and then at minimum power for 4 s, so you can see which fan (or group on a splitter) is on which header. Channels can be renamed.
- The fan profile can also be changed from the tray icon menu and with a mouse button (*SVITAC: next fan profile*). The icon tooltip shows the active profile.
- Power goes up immediately and comes down slowly (at most 4 % every 2 s), so the fans don't "pump".

## v2.3.0
- **New Fans page:** speed (rpm) and current power of every fan on the motherboard, with a rotor that spins while the fan is running, and the CPU, motherboard and GPU temperatures with a graph of the latest readings. Temperatures above 70 °C are marked orange and above 85 °C red.
- **Read only:** the fans are still controlled by the BIOS; SVITAC writes nothing to the chip. On the first reading the motherboard, chip and all channels are written to `log.txt`, and *Open report* shows the full report (`ventilatori-izvjestaj.txt`). Fan curves and profiles will follow from it.
- **The tray icon tooltip** also shows the CPU and GPU temperatures and the CPU fan speed.
- LibreHardwareMonitorLib (MPL-2.0) with the PawnIO driver is used, so the program has to run as administrator. The option is off until you turn it on on the Fans page.

## v2.2.1
- **Tray icon, right click:** a list of all devices (keyboard, mouse, ASRock RGB, Kingston Fury) with their status. Clicking a device excludes it from effects (its LEDs stay off), and clicking again brings it back. The choice is remembered.
- **Tray icon, tooltip:** besides the profile and bank it now also shows the mouse battery, current DPI, report rate and the active profile in the mouse.
- **Portrait monitor:** on the Lighting page the device picture takes only as much height as it needs at the window's width, so the controls below get the rest.
- **Mouse:** the tabs on the Mouse page are sized for the longest translation, so "Performance and memory" and similar names fit.

## v2.2.0
- **New Mouse page (G502 X PLUS):** advanced mouse settings directly in SVITAC, without G HUB. The settings are written to the mouse's onboard memory (HID++ 0x8100, the same profile format as in libratbag), so they work even when SVITAC isn't running, and on another PC.
- **DPI and sensor:** up to 5 DPI levels (100–25,600, step according to the sensor) with a slider and exact input, the default level and the level for DPI shift (sniper).
- **Buttons:** every mouse button (left, right, wheel, wheel tilt, G4–G9) is assigned an action: mouse buttons, DPI up/down/cycle/shift, profile change, a keyboard key or combination, media keys or disabled. The button is chosen on the mouse picture or from a list, and the factory action is restored with one click. Left click always stays on at least one button.
- **SVITAC actions on mouse buttons:** macro G1–G5 from the active bank, next or previous lighting effect and next bank. For these the mouse sends a key F13–F24, and SVITAC turns it into the action while it's running.
- **Performance and memory:** report rate (125–1000 Hz), five onboard profiles (clicking a slot reads it, *Apply* writes and activates it), the mouse's operating mode and battery status. The battery is also shown in the sidebar.
- Before writing, the program reads the existing profile from the mouse (or the factory one, if the slot hasn't been written yet) and changes only the DPI, rate and buttons, so the lighting and other profile fields stay untouched. Everything that is read and written is recorded in `log.txt`.

## v2.1.0
- **Colour palettes:** a new *Lighting → Colour palettes* card with 65 ready-made palettes of eight colours each, in the categories Neon, Nature, Fire and ice, Games, Pastel, Monochrome and Flags. Clicking a palette applies it immediately to the selected effect or, with *Apply to: All effects*, to all effects at once. Effects with two colours take the most vivid colour from the palette and the colour that differs from it the most.
- **Your own palettes:** *Save as palette* saves the effect's current colours to the *Custom* category (right-click a palette: rename or delete). There are also *Reverse order* and *Random palette*.
- **Up to eight colours per effect:** effects with colour transitions (wave, colour cycle, spiral, radial rainbow, gradient, mosaic, VU meter, spectrum) now blend 2, 4, 6 or 8 colours. The number is chosen in *Effect colours → Use colours*, and Colours 1–8 are in two columns. Colours not currently in use stay remembered.
- **Futuristic scroll bars:** the lighting controls list, Settings, the G key, macro step, profile and application lists and the palette list have a thin HUD bar with a cyan thumb (dragging, clicking the track and the mouse wheel). Multi-line text fields and drop-down lists get dark Windows scroll bars.
- Settings from older versions still work: an effect with Colours 3 and 4 opens with four colours.

## v2.0.1
- **Faster keyboard with no "busy" errors (like SignalRGB):** colour packets go out without waiting for acknowledgement, but each packet is followed by a pause of about 1 ms, which is how long the keyboard needs to process it. That way the keyboard's queue doesn't overflow. If it still reports "busy", the pause gets longer by itself, and when things are calm it goes back to 1 ms. The commit also goes out without waiting.
- **Fewer packets per frame:** partial packets end with an end marker (0xFF) as in OpenRGB, so there's no longer any need to pad them with other keys or to send only full large packets. A colour with more than 4 keys goes in one large packet. If the keyboard doesn't accept this, the program falls back to the old method by itself.
- **Number of packets based on keyboard speed:** the program measures how long one packet takes and gives each frame only as many packets as fit in the frame time. When exact colours need more, similar shades are merged into the same large packet, and if even that doesn't fit, the remaining keys are refreshed in the next frame.
- **Animations are just as fast when the program isn't in focus:** Windows slows down background programs (EcoQoS power throttling, and Windows 11 then ignores the precise timer, so pauses last ~15 ms). SVITAC turns this off for itself and uses a high-resolution timer for pauses.
- **The keyboard has its own thread:** effects, the mouse, motherboard and memory no longer wait for the keyboard, and the keyboard always gets the newest frame (intermediate frames are skipped instead of piling up). Colour and effect changes show up immediately.
- **Interface:** the drop-down menus are in HUD style (dark, border with a cut corner, cyan accent, "V" arrow), and the bottom edge of the profile menu is no longer cut off. The telemetry fields in the header are as wide and tall as needed (no clipping and no gap below the numbers). Tiles in Settings are the same width. In macros the G1–G5 column is wider, and the buttons on the right are no longer cut off.

## v2.0.0
- **New name: SVITAC.** The program is no longer just for the G815; it also controls the mouse, motherboard and memory, so it is now called SVITAC. The exe is `SVITAC.exe`, and the settings are in `%APPDATA%\SVITAC`. On first launch, settings, profiles and macros from the old `%APPDATA%\G815Studio` folder are copied over automatically, and starting with Windows switches to the new name.
- **New futuristic interface:** a dark HUD theme with cut corners and a cyan accent, embedded fonts (Chakra Petch, Barlow, JetBrains Mono), devices in the sidebar with a status indicator, hexagonal M1–M3 bank buttons, telemetry in the header (FPS with a graph, packets, send time, busy), effect tiles with animated LEDs, round dials for speed and brightness, a segmented direction picker, macro steps as a timeline and a bloom glow around the keys in the keyboard picture.
- **New icons:** a firefly in a hexagon for the app, the tray and the logo.
- **Six languages:** Croatian, English, German, French, Spanish and Italian. By default it follows the Windows language (Bosnian and Serbian use Croatian, all others English), and it can be changed in *Settings → Jezik / Language* without restarting.
- Macro variables also have English names: `{date}`, `{time}` and `{response}` (the old `{datum}`, `{vrijeme}` and `{odgovor}` still work).

## v1.8.1
- **Lighting follows the monitors:** when the monitors turn off to save power, the program turns off all lighting (keyboard, mouse, PC and memory). When the monitors turn back on (e.g. by moving the mouse or pressing a key), the lighting comes back as it was. Dimmed screens don't turn off the lighting. It is on by default and can be turned off in *Settings → General*. If the lighting was turned off from the tray (*Turn off lighting*), it stays off when the monitors turn on.

## v1.8.0
- **Mouse in the picture:** the G502 X PLUS is drawn to the right of the keyboard, with an arc of 8 LEDs. The LEDs are selected and painted with the brush like keys, clicking the mouse body selects all of them, and a "Mouse" button has been added to the quick selection. Effects carry over to the mouse according to the real position of the LEDs.
- **PC RGB lighting (ASRock Polychrome USB):** the program finds the RGB controller on ASRock motherboards (e.g. B760M Pro RS), switches it to direct mode and sends colours to all LEDs on the ARGB and RGB headers. The outputs are drawn as strips below the keyboard, so all effects carry over to the fans and LED strips too (every ARGB LED gets its own colour from the effect, so effects flow smoothly along fans and strips). It is enabled in *Settings → PC (ASRock RGB)*, and a single colour, swapping red and green and entering the number of LEDs per ARGB output are also possible. On exit the motherboard returns to its previous lighting.
- **Everything turns off on exit:** the keyboard, mouse and ASRock outputs stay off after the program closes (the keyboard doesn't go back to its built-in effects). This can be disabled in *Settings → General*. After the PC restarts, the keyboard and mouse bring back their built-in effects by themselves until the program starts.
- **Device layout:** the mouse, memory and each PC output can be moved around the picture with the mouse (*Lighting → Device layout → Move devices with the mouse on the picture*). An output can be a strip (horizontal or vertical) or a circle for fans, with its own size. The LED direction can be reversed on every device except the keyboard (including the mouse and memory). Effects reach devices according to their place in the picture, so a wave or scanner moves smoothly across all devices.
- **Mirror:** every device except the keyboard can be mirrored, so the second half of a strip, fan, mouse or memory repeats the first.
- **Four colours:** effects with colour transitions (wave, colour cycle, spiral and radial rainbow, gradient wave, mosaic, VU meter, spectrum) can blend up to four of your own colours.
- **Default colours:** the *Default colours for this effect* and *Default colours for all effects* buttons restore the factory colours (speed and direction stay).
- **More reliable and faster keyboard:** a packet the keyboard rejects (busy) no longer repeats the whole frame; only its keys are resent. Packets go in smaller groups, nearly identical colours share a packet, and when the picture settles all keys are refreshed once more, so none is left lit.
- Zones the keyboard rejects as non-existent (error 0x02, e.g. left over from the zone tester) are recognised by the program and no longer sent, so the repeated errors in the log disappear.
- A circle (fan) can also light up linearly: the effect reaches it LED by LED like a straight strip (*Circle lights linearly*).
- *Off* and *Turn off lighting* also turn off the mouse and PC when they are in single-colour mode.
- The scanner has a direction choice (left-right or up-down), and the wave and gradient wave also have a *Bottom → top* direction.
- The LEDs on the motherboard (PCB) light up individually and are shown in the output menu under *Settings → PC*.
- The mouse and ASRock strips appear in the picture even when they connect only after the window opens (before, the picture didn't refresh).
- **Memory (Kingston Fury DDR4/DDR5):** the program finds modules by their "FURY" signature (DDR5 at 0x60–0x67, DDR4 at 0x58–0x5F), switches them to direct mode and colours all 12 LEDs per module, so the memory follows the effects. The modules are drawn below the mouse. It is enabled in *Settings → Memory*. On exit they turn off or go back to their previous mode. Nothing is ever written to SPD. This needs the PawnIO driver: the program carries the official PawnIO 2.2.0 and SMBus module inside, installs it only when needed and removes it on exit (if you didn't have it before). The program then has to run as administrator (the "Restart as administrator" button). SignalRGB and similar programs must not run at the same time. Licences and sources are in `third_party/pawnio`.
- `log.txt` records what was found on the ASRock controller (outputs, number of LEDs, raw responses), for checking on a real motherboard.

## v1.7.1
- Keyboard: if it does reject a colour packet (error 0x02), all colours are resent immediately, so no key is left un-refreshed.
- Mouse: while it sleeps, only the first failed attempt to take control is written to the log, not every one.

## v1.7.0
- **Mouse – every LED separately:** if the mouse has feature 0x8081 (e.g. the G502 X PLUS with 8 LEDs), the program controls every LED separately. In "Follow keyboard effect" mode the LEDs are arranged in a column to the right of the numpad, so wave, fire, spectrum and other effects are visible along the length of the mouse too.

## v1.6.4
- **Keyboard:** large colour packets are sent only when full (13 keys); the rest go in small packets padded with other keys. This also gets rid of the last 0x02 errors.
- **Mouse:** all of the mouse's HID++ features and the list of its built-in effects are written to the log (to evaluate controlling individual LEDs).

## v1.6.3
- **Mouse:** the colour is now actually set. The colour command sends the "temporary (RAM)" flag (previously 0, so the mouse ignored it), and only colour control is taken over, not power. When the mouse rejects a colour after sleeping, control is taken over again immediately.
- **Keyboard:** removed two zones that made it reject whole colour packets (error 0x02): the game mode key (it only has a white light, it isn't RGB) and a virtual mouse zone that could leak into keyboard packets.

## v1.6.2
- Mouse: a new option *Full control (host mode)* for mice whose onboard profile overwrites the colour; more detailed logging of the mouse's responses.
- Keyboard: empty slots in small colour packets are filled with other real keys (the G815 rejects both zeros and repeating the same key); on an error the log lists the zones of the rejected packet.

## v1.6.1
- An attempt to fix error 0x02 with partial colour packets (by repeating the last key).
- The same HID++ error is written to the log at most once a minute.

## v1.6.0
- **Logitech mouse lighting** (e.g. G502 X PLUS), over the LIGHTSPEED receiver or cable: the mouse follows the keyboard effect (it sits to the right of the numpad, so wave, fire and spectrum carry over to it) or lights up in a single colour. It is enabled in *Settings → Mouse*.
- The mouse's DPI and buttons stay as they are set in the mouse itself; on exit the mouse gets its own effects back.

## v1.5.0
- **Colours per effect:** every effect remembers its own colours, speed and direction. Clicking an effect tile shows exactly its colours, named by purpose (e.g. *Flame / Flame tips*, *Column bottom / top*, *Star / Sky*).
- **Rainbow or your own colours:** Rainbow wave, Colour cycle, Spiral rainbow, Radial rainbow and Mosaic can blend two chosen colours instead of a rainbow.
- Fire, Rain, Scanner and Lightning now also use a second colour.
- **Effects on all keys:** the logo, G keys and round keys take part in waves, fire, spectrum and other effects.
- **Media keys:** correct zones (Previous 0x9E, Play/Pause 0x9B, Next 0x9D, Mute 0x9C).

## v1.4.0
- Added RGB lighting for the game mode key, the brightness key and the media keys. They can be selected and painted, and in the picture they light up in the key's colour.
- Quick selection *Media and top keys*.
- Zone tester: stepping through free zones, manually or automatically.

## v1.3.1
- **Sending colours like OpenRGB:** packets go out without waiting for acknowledgement, and unused bytes are zeros. Colour changes are several times faster.
- Fixed: *Off* and *Turn off lighting* now turn off all keys.
- Error 0x08 (busy) no longer slows down the lighting.

## v1.3.0
- **Real-time audio:** capturing sound from the speakers (WASAPI loopback) and FFT, with a delay of about 20 ms.
- VU meter: instant rise, fast fall, 12 steps. Audio effects run at least at 60 FPS.
- **11 new effects inspired by OpenRGB:** Audio spectrum, Bass pulse, Spiral rainbow, Radial rainbow, Gradient wave, Starry sky, Rain/Matrix, Fire, Scanner, Lightning, Mosaic.

## v1.2.1
- Fewer packets per frame in animations.
- Send diagnostics in the status bar: FPS, packets per frame, send time.

## v1.2.0
- **Macros – HTTP request:** method, URL, headers, body, timeout, notification with the result.
- **Macros – Value input:** the macro asks for a value in a window on top of all the others.
- Variables in steps: `{naziv}` (name), `{naziv:url}`, `{datum}` (date), `{vrijeme}` (time), `{clipboard}`, `{status}`, `{odgovor}` (response).

## v1.1.0
- **New interface:** dark theme, side menu, header with status, cards and effect tiles, dark dialogs and a tray menu.
- **New keyboard picture:** black raised keys with a sheen, round M1–MR keys and media keys, Caps/Num Lock indicators, a volume wheel.
- The bank is changed by clicking M1/M2/M3 in the picture.
- Layout: left Shift without a key to the left of Y, G1–G5 aligned to the Ctrl row.

## v1.0.1
- Faster animated lighting, more precise frame timing, a VU meter that depends on real time.

## v1.0.0
- First version: a colour for every key, effects, macros on G1–G5 in three banks (recording from the keyboard too), profiles with automatic switching by application, a tray icon, starting with Windows.
