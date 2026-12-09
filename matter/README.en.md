<p><a href="README.md">Hrvatski</a> · <b>English</b></p>

# SVITAC Matter bridge

A small helper program (`svitac-matter.exe`) that presents SVITAC to Google Home (and other Matter controllers) as a Matter bridge over a Wi-Fi/IP network:

- one colour light (*Extended Color Light*): on/off, brightness, colour (hue/sat, xy, white colour temperature),
- one switch (*On/Off Plug-in Unit*) for each selected effect.

It is built on [matter.js](https://github.com/matter-js/matter.js) (Apache-2.0). `build.mjs` bundles it into a single file with esbuild and embeds it in a copy of `node.exe` ([Node SEA](https://nodejs.org/api/single-executable-applications.html)), then compresses it with Brotli into `../third_party/matter/svitac-matter.exe.br`. `SVITAC.csproj` embeds that file into `SVITAC.exe` if it exists.

## Talking to SVITAC

SVITAC starts the bridge with the `SVITAC_MATTER_CONFIG` variable (path to the JSON settings: port, code, discriminator, VID/PID, names) and talks to it line by line:

- **stdout** `@@{json}` → events: `ready`, `pairing` (QR, manual code, 21×21 QR matrix, paired state), `light`, `level`, `color`, `effect`, `log`, `error`. Other lines (stdout and stderr) are the matter.js log.
- **stdin** `{json}` → commands: `state` (SVITAC state: on, level, r/g/b, effect), `pairing`, `quit`. When stdin is closed, the bridge shuts down cleanly.

## Building and testing

```
npm ci
node build.mjs                          # dist/svitac-matter(.exe) and ../third_party/matter/svitac-matter.exe.br
node test/run-test.mjs                  # bridge from source + a real Matter controller (pairing, commands, state)
node test/run-test.mjs dist\svitac-matter.exe
```

Without IPv6 (e.g. a Linux container): `FAKE_IPV4=1 node --import ./test/fake-ipv4.mjs test/run-test.mjs`.
