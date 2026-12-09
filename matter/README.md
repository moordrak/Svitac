<p><b>Hrvatski</b> · <a href="README.en.md">English</a></p>

# SVITAC Matter most

Mali pomoćni program (`svitac-matter.exe`) koji SVITAC predstavlja Google Homeu (i drugim Matter kontrolerima) kao Matter most preko Wi-Fi/IP mreže:

- jedno svjetlo u boji (*Extended Color Light*): paljenje/gašenje, svjetlina, boja (hue/sat, xy, temperatura bijele),
- po jedan prekidač (*On/Off Plug-in Unit*) za svaki odabrani efekt.

Napisan je na [matter.js](https://github.com/matter-js/matter.js) (Apache-2.0). `build.mjs` ga s esbuildom spoji u jednu datoteku i ugradi u kopiju `node.exe` ([Node SEA](https://nodejs.org/api/single-executable-applications.html)), pa ga Brotlijem komprimira u `../third_party/matter/svitac-matter.exe.br`. `SVITAC.csproj` tu datoteku ugradi u `SVITAC.exe` ako postoji.

## Razgovor sa SVITCEM

SVITAC pokreće most s varijablom `SVITAC_MATTER_CONFIG` (putanja do JSON postavki: port, kod, diskriminator, VID/PID, imena) i razgovara s njim redak po redak:

- **stdout** `@@{json}` → događaji: `ready`, `pairing` (QR, ručni kod, QR matrica 21×21, uparenost), `light`, `level`, `color`, `effect`, `log`, `error`. Ostali retci (stdout i stderr) su log matter.js.
- **stdin** `{json}` → naredbe: `state` (stanje SVITCA: on, level, r/g/b, effect), `pairing`, `quit`. Zatvoren stdin = most se uredno ugasi.

## Izrada i test

```
npm ci
node build.mjs                          # dist/svitac-matter(.exe) i ../third_party/matter/svitac-matter.exe.br
node test/run-test.mjs                  # most iz izvornog koda + pravi Matter kontroler (uparivanje, naredbe, stanje)
node test/run-test.mjs dist\svitac-matter.exe
```

Bez IPv6 (npr. Linux kontejner): `FAKE_IPV4=1 node --import ./test/fake-ipv4.mjs test/run-test.mjs`.
