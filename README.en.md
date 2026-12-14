<p align="center"><img src="docs/svitac.png" width="128" alt="SVITAC"></p>

<p align="center"><a href="README.md">Hrvatski</a> · <b>English</b></p>

# SVITAC

A lightweight program for RGB lighting and macros on Windows 10/11 (formerly *G815 Studio*). It controls the **Logitech G815 LIGHTSYNC** keyboard, the **Logitech G502 X PLUS** mouse (and other Logitech RGB mice), **ASRock Polychrome** motherboard lighting (ARGB and RGB headers), **Kingston Fury** memory, **ASUS Aura, MSI Mystic Light, Corsair and Razer Chroma** devices, LED strips with a **WLED** controller on the network and lamps from **Home Assistant**, and it shows up in **Google Home** as a Matter light. All devices follow the same effects.

SVITAC controls the lighting of every key, effects, macros on the G keys and profiles. It lives as a small tray icon, with no background service and no telemetry. It has no external dependencies: it talks to devices directly over USB (Logitech's HID++ 2.0 protocol) and SMBus, the same way OpenRGB does.

The interface is available in **Croatian, English, German, French, Spanish and Italian**. By default it follows the Windows language, and it can be changed in *Settings → Jezik / Language*.

> The screenshots below show the Croatian interface.

![Lighting – rainbow wave](docs/screenshots/osvjetljenje-val.png)

The list of changes by version is in [CHANGELOG.en.md](CHANGELOG.en.md). Up to version 1.8.1 the program was developed in the [moordrak/G815Studio](https://github.com/moordrak/G815Studio) repository, and from v2.0.0 here, with its full history.

## Download

Download the latest version from [Releases](../../releases). `SVITAC.exe` is a single self-contained file: nothing needs to be installed, not even .NET.

Before the first launch, fully close Logitech G HUB, including from the tray.

## Features

### Lighting
- **A colour for every key:** click or drag across keys and paint them with the brush. Quick selections: letters, WASD, F keys, numpad, G keys, media…
- **All RGB keys:** besides the main keys and G1–G5 there are also the logo, the game mode key, the brightness key and the media keys.
- **40 effects:** static, breathing, rainbow wave, colour cycle, reaction to key presses, ripples from key presses, VU meter, audio spectrum, bass pulse, spiral and radial rainbow, gradient wave, starry sky, rain/Matrix, fire, scanner, lightning, mosaic, aurora, plasma, heartbeat, fireworks, typing heatmap, timer (Pomodoro), spinner, snake, game of life, system temperature, scrolling text, devourer, picture (8 pixel art pictures), screen colours, off, plus 7 Christmas effects (Christmas lights, snowfall, Christmas tree, candy cane, Advent wreath, shooting star, snowflake typing).
- **Every effect has its own colours, speed and direction.** Rainbow effects can also use your own colours.
- **Real-time audio:** effects follow the music from the speakers with a delay of about 20 ms (WASAPI loopback + FFT).

| Fire | Starry sky | Static (WASD highlighted) |
|---|---|---|
| ![Fire](docs/screenshots/osvjetljenje-vatra.png) | ![Starry sky](docs/screenshots/osvjetljenje-zvijezde.png) | ![Static](docs/screenshots/osvjetljenje-staticno.png) |

### Mouse (G502 X PLUS)
- **DPI levels** (up to 5, 100–25,600), the default level and **DPI shift** (sniper).
- **Button actions:** mouse buttons, DPI, profiles, keyboard keys and key combinations, media keys, disabled, or SVITAC actions (macro G1–G5, the button's own macro, next effect, next bank).
- **Report rate** (125–1000 Hz), **five onboard profiles** and battery status.
- Everything is written to the **mouse's memory**, so it works even without the program.

![Mouse](docs/screenshots/mis.png)

### Fans and temperatures
- **Speed and power** of every fan on the motherboard (Super I/O, e.g. the Nuvoton on the ASRock B760M Pro RS).
- **Temperatures** of the CPU, motherboard and graphics card, with a short graph of the latest readings. CPU and GPU temperatures are also shown in the tray icon tooltip.
- **Profiles** BIOS, Quiet, Normal and Full power: per channel BIOS, fixed power or a **curve** (CPU, GPU or whichever is hotter), with a curve editor and a channel test.
- **Safeguards:** the pump at least 60 %, other fans 20 %, 100 % above a set temperature, and on exit, sleep or a crash control is handed back to the BIOS.
- Requires administrator rights (the PawnIO driver, the same one used for RAM).

![Fans](docs/screenshots/ventilatori.png)

### WLED (LED strips on the network)
- **Automatic discovery** of WLED controllers (ESP8266/ESP32) via mDNS (`_wled._tcp`), a local subnet scan, or entering the address by hand. A device is remembered by its MAC address, so SVITAC finds it even when it gets a new IP address.
- **Follows SVITAC effects:** colours are sent in real time (UDP DNRGB, port 21324, up to ~60 FPS). The strip appears in the picture on the Lighting page and can be moved, rotated or arranged in a circle just like the PC outputs.
- **A strip laid out as a rectangle (e.g. around a desk):** the strip is split into sections by side (number of LEDs, direction, skipping), so effects follow the shape of the desk. Sections can be checked with colours on the strip itself.
- **WLED's own effect:** power, brightness, colour, effect, palette, speed and intensity from SVITAC (JSON API).
- On exit the device turns off (or goes back to its own effect), and it also turns off when the monitors turn off. If the program crashes, WLED returns to its own effect by itself within 2 s.

![WLED](docs/screenshots/wled.png)

### Lamps from Home Assistant
- **Directly over the REST API:** the HA address and a long-lived access token, with no add-ons in HA. The token is stored encrypted.
- **Choosing lamps:** a list of all `light.*` entities; tick the ones that should follow the SVITAC theme.
- **Static theme colours:** each lamp gets a colour from the current effect (or a fixed Colour 1–8) and the profile brightness. `light.turn_on` calls are rate-limited (at most one per lamp every 1.5 s), so it also works with Tuya lamps over the cloud.
- On exit the lamps return to the state they were in before SVITAC (or turn off), and they also turn off when the monitors turn off.

![Lamps](docs/screenshots/lampe.png)

### Google Home (Matter, not tested on devices)
- **SVITAC as a Matter device:** the *Google Home* page starts a small bridge (`svitac-matter.exe`, [matter.js](https://github.com/matter-js/matter.js)) that presents itself to Google Home over Wi-Fi, without Home Assistant and without Thread.
- **A colour light:** turning all lighting on and off, profile brightness and colour ("Hey Google, set Svitac to red"). A colour temporarily paints everything in a single colour; any change in SVITAC brings back the profile's effect.
- **Effects as switches:** the selected effects (by default Rainbow, Breathing, Colour cycle, Fire, Aurora, Spectrum) are separate devices with names of your choice ("Hey Google, turn on Fire"). The default switch names are in Croatian (e.g. "Vatra" for Fire) and can be renamed on the page. An effect can also get a palette ("turn on Matrix forest").
- **Palettes as switches:** the selected colour palettes are separate devices that colour the effect that is currently running ("turn on Matrix", then "turn on Forest").
- **Pairing:** a QR code and a manual code on the page, with a button that adds a firewall rule. A test device needs a Matter integration in the [Google Home Developer Console](https://console.home.google.com/) with Vendor ID `0xFFF1` and Product ID `0x8000`.
- `log.txt` contains `Matter: …` lines.

### Video desktop wallpaper (Windows 10 and 11)
- **Video behind the icons:** SVITAC plays the chosen video (MP4 and other formats Windows can play) as the desktop wallpaper, muted and on a loop.
- **Across all screens or each one separately:** one video and effect span both (or all) screens, or each screen has its own window and, if you like, its own video. Display modes: *Fill* (crops edges), *Stretch*, *Whole video* or *Manual* (zoom and shift).
- **Colours follow the effect, live:** the hue, saturation, brightness and contrast of the video follow the selected effect (the main colour of the video becomes the effect colour, breathing breathes through the wallpaper too…), with tinting in the effect colour and manual adjustments. Everything is done by a pixel shader on the graphics card; the video is not re-encoded.
- **Power saving:** pauses while a game or app is full screen (optionally also when a window is maximised) and when the monitors or all lighting turn off.

![Video wallpaper](docs/screenshots/pozadina.png)

### ASUS, MSI, Corsair and Razer (not tested on devices)
- **ASUS Aura:** the USB controller on the motherboard (motherboard LEDs and ARGB headers) and ENE chips on SMBus (motherboard and memory).
- **MSI Mystic Light:** the whole motherboard gets a single colour from the effect (USB feature report, nothing saved permanently).
- **Corsair:** Lighting Node Pro / Core and Commander Pro (ARGB channels with fans and strips).
- **Razer Chroma:** keyboards, mice, mouse mats and the ARGB controller, row by row of the matrix.
- Each kind of support is **off by default** (*Settings → Other RGB devices*). New devices are found with the *Settings → Scan for new devices* module, where you choose what gets scanned. **Nothing is scanned at startup if devices are already configured:** only the saved devices are connected.
- SMBus is scanned only on request and only at addresses 0x40, 0x4E, 0x4F and 0x70–0x77. The Kingston Fury memory addresses (0x58–0x67) and SPD (0x50–0x57) are left alone, and nothing is ever written to SPD.
- The protocols are based on the public work of the OpenRGB and OpenRazer projects, but they have not been tested on real hardware.

### Macros
- **G1–G5 in three banks (M1/M2/M3):** 15 macros per profile.
- **G key actions:** instead of a macro, a key can cycle effects, palettes or 3D scenes, select a device (it breathes quickly) and turn it off or on with a double press, or change brightness (press up, double press down).
- **Mouse button macros:** every G502 X PLUS button (except left and right) has its own macro, independent of the bank. The button runs it once you assign it the *SVITAC: this button's macro* action on the *Mouse* page.
- **A page organised by device:** a *Keyboard* tile (banks and G1–G5), a *Mouse* tile (mouse buttons), a recording bar and, below it, a large panel with the contents of the selected macro.
- **Steps:** key or key combination, key down/up, delay, type text (including č/ć/š/đ/ž), run a program, **HTTP request** (e.g. a Home Assistant webhook) and **value input**.
- **Variables:** `{name}` (a value you enter), `{name:url}`, `{date}`, `{time}`, `{clipboard}`, `{status}`, `{response}`.
- **Modes:** once, repeat while the key is held, toggle on/off.
- **Recording** from the program or directly from the keyboard: **MR → type → G key**.

![Macros](docs/screenshots/makroi.png)

### Profiles and more
- **Profiles** with automatic switching based on the focused application (e.g. `cs2.exe`).
- **Tray icon:** open the window, quickly change profile, turn off lighting, exit.
- **Power saving:** when the monitors turn off, all lighting turns off too, and it comes back when they turn on (can be disabled in Settings).
- Start with Windows (in the tray).
- ISO (European) and ANSI layouts.
- Six interface languages (hr, en, de, fr, es, it).
- **Five interface styles** (*Settings → General → Appearance*): HUD (the original), Glass (Windows 11), Graphite (a narrow icon bar), Aurora (menu at the top, glow in the palette colours) and Studio (light theme).

| Glass | Graphite |
|---|---|
| ![Glass](docs/screenshots/tema-staklo.png) | ![Graphite](docs/screenshots/tema-grafit.png) |

| Aurora | Studio |
|---|---|
| ![Aurora](docs/screenshots/tema-aurora.png) | ![Studio](docs/screenshots/tema-studio.png) |

| Profiles | Settings |
|---|---|
| ![Profiles](docs/screenshots/profili.png) | ![Settings](docs/screenshots/postavke.png) |

> The screenshots are taken automatically by GitHub Actions on Windows with no keyboard connected, so they say "Tipkovnica nije spojena" (Keyboard not connected). The profiles and macros in the pictures are examples.

## Usage

- **Logitech G HUB must be fully closed** (including from the tray). It is best to uninstall it or disable it from starting with Windows, otherwise it takes over the keyboard.
- The keyboard must be connected with the **USB cable**.
- When you close SVITAC (Exit in the tray), all lighting stays off (this can be disabled in *Settings → General*).
- Settings are in `%APPDATA%\SVITAC\settings.json`, and the log is `log.txt` in the same folder. On the first launch of v2.0.0, settings, profiles and macros from the old `%APPDATA%\G815Studio` folder are copied over automatically, and starting with Windows switches to the new name. You can delete the old `G815Studio.exe`.

## If a key doesn't light up correctly

If a key doesn't respond, go to **Settings → Zone tester and correction**:

1. Pick the key from the list.
2. Turn on *Automatic sweep* or use the *Previous free / Next free* buttons.
3. When the key lights up white, click **Assign**.

## Building

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
2. Run `build.bat`.
3. The finished program is `publish\SVITAC.exe`.

The Google Home bridge additionally needs [Node.js 22](https://nodejs.org/): in the `matter` folder run `npm ci` and `node build.mjs` before `build.bat` (without it SVITAC still works, just without the Google Home page). See [matter/README.en.md](matter/README.en.md).

The `build.yml` workflow builds the exe on every push. When a release is published, it attaches the exe to the release. The `screenshots.yml` workflow refreshes the pictures in this README.

## Technical notes

- The interface is WinForms with custom drawing (GDI+). The Chakra Petch, Barlow and JetBrains Mono fonts are embedded in the exe (SIL OFL licence, in `res/fonts`). Translations are in `res/lang/<language>.json`, and the key is the original Croatian text.

- HID++ feature indices are discovered dynamically: 0x8081 per-key lighting, 0x8100 onboard profiles (host mode), 0x8010 G keys, 0x8020 M keys, 0x8030 MR.
- Mouse: onboard profiles 0x8100 (reading and writing sectors with CRC-CCITT, profile format as in libratbag), sensor DPI 0x2201, report rate 0x8060 and battery 0x1004/0x1000.
- Fans and temperatures: [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) 0.9.6 (MPL-2.0) with the PawnIO driver. Only the motherboard, CPU and GPU are enabled, while memory (SMBus) stays with SVITAC. On the first reading all channels go to `log.txt`, and a full report to `ventilatori-izvjestaj.txt`.
- WLED: discovery via an mDNS PTR query for `_wled._tcp.local` on all network adapters and a check of `/json/info`, control via `/json/state`, real-time effects over the UDP DNRGB protocol (up to 489 LEDs per packet, 2 s timeout). Everything goes to `log.txt` tagged `WLED:`.
- Video wallpaper: a window behind the icons (Progman is sent `0x052C`, and the video is placed in the `WorkerW` behind `SHELLDLL_DefView`; on Windows 11 24H2 `WorkerW` is a child of Progman). The video is played by a WPF `MediaElement` on its own thread, and colours are changed by a `ShaderEffect` (ps_2_0, compiled at startup with `d3dcompiler_47.dll`). Everything goes to `log.txt` tagged `Pozadina:`.
- Colours are sent the way OpenRGB does it: only changed keys, grouped by colour (up to 13 keys per packet), without waiting for acknowledgement, with a commit at the end.
- Reactive effects and recording use a global keyboard hook. It is active only while needed.
- Macros send scan codes (SendInput), so they work in most games. Some games with anti-cheat block synthetic input.
