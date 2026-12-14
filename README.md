<p align="center"><img src="docs/svitac.png" width="128" alt="SVITAC"></p>

<p align="center"><b>Hrvatski</b> · <a href="README.en.md">English</a></p>

# SVITAC

Program za RGB osvjetljenje i makroe na Windowsima 10/11. Upravlja tipkovnicom **Logitech G815 LIGHTSYNC**, mišem **Logitech G502 X PLUS** (i drugim Logitechovim RGB miševima), **ASRock Polychrome** rasvjetom na matičnoj ploči (ARGB i RGB headeri) i memorijom **Kingston Fury**, uređajima **ASUS Aura, MSI Mystic Light, Corsair i Razer Chroma** te LED trakama s **WLED** kontrolerom na mreži i lampama iz **Home Assistanta**, a u **Google Homeu** se pojavi kao Matter svjetlo. Svi uređaji prate iste efekte.

SVITAC upravlja osvjetljenjem svake tipke, efektima, makroima na G tipkama i profilima. Živi kao mala ikona u trayu, bez servisa u pozadini i bez telemetrije. Nema vanjskih ovisnosti: uređajima upravlja izravno preko USB-a (Logitechov HID++ 2.0 protokol) i SMBus-a, na isti način kao OpenRGB.

Sučelje je na **hrvatskom, engleskom, njemačkom, francuskom, španjolskom i talijanskom**. Po zadanom prati jezik Windowsa, a mijenja se u *Postavke → Jezik / Language*.

![Osvjetljenje – val duge](docs/screenshots/osvjetljenje-val.png)

Popis promjena po verzijama je u [CHANGELOG.md](CHANGELOG.md). Do verzije 1.8.1 program se razvijao u repozitoriju [moordrak/G815Studio](https://github.com/moordrak/G815Studio), a od v2.0.0 ovdje, s cijelom poviješću.

## Preuzimanje

Najnoviju verziju preuzmi u [Releases](../../releases). `SVITAC.exe` je jedna samostalna datoteka, ne treba ništa instalirati, a ni .NET.

Prije prvog pokretanja potpuno zatvori Logitech G HUB, i iz traya.

## Mogućnosti

### Osvjetljenje
- **Boja svake tipke posebno:** klikni ili povuci preko tipki pa ih oboji kistom. Brzi odabir: slova, WASD, F tipke, numerička, G tipke, mediji…
- **Sve RGB tipke:** uz glavne tipke i G1–G5 tu su i logo, tipka za igre, tipka za svjetlinu i medijske tipke.
- **40 efekata:** statično, disanje, val duge, izmjena boja, reakcija na pritisak, valovi od pritiska, VU metar, spektar zvuka, bas puls, spiralna i radijalna duga, gradijentni val, zvjezdano nebo, kiša/Matrix, vatra, skener, munja, mozaik, polarna svjetlost, plazma, otkucaj srca, vatromet, toplinska karta tipkanja, tajmer (Pomodoro), rotirka, zmija, igra života, temperatura sustava, tekst koji prolazi, proždirač, slika (8 pixel art slika), boje sa zaslona, isključeno te 7 božićnih (božićne lampice, snijeg, bor, slatki štapić, adventski vijenac, zvijezda repatica, snježni otisak).
- **Svaki efekt ima svoje boje, brzinu i smjer.** Efekti s dugom mogu koristiti i vlastite boje.
- **Zvuk u stvarnom vremenu:** efekti prate glazbu sa zvučnika uz kašnjenje od oko 20 ms (WASAPI loopback + FFT).

| Vatra | Zvjezdano nebo | Statično (WASD istaknut) |
|---|---|---|
| ![Vatra](docs/screenshots/osvjetljenje-vatra.png) | ![Zvjezdano nebo](docs/screenshots/osvjetljenje-zvijezde.png) | ![Statično](docs/screenshots/osvjetljenje-staticno.png) |

### Miš (G502 X PLUS)
- **DPI razine** (do 5, 100–25 600), zadana razina i **DPI shift** (snajper).
- **Radnje tipki:** tipke miša, DPI, profili, tipke i kombinacije s tipkovnice, medijske tipke, onemogućeno ili SVITAC radnje (makro G1–G5, vlastiti makro tipke, sljedeći efekt, sljedeća banka).
- **Brzina izvještavanja** (125–1000 Hz), **pet ugrađenih profila** i stanje baterije.
- Sve se upisuje u **memoriju miša**, pa radi i bez programa.

![Miš](docs/screenshots/mis.png)

### Ventilatori i temperature
- **Okretaji i snaga** svakog ventilatora na matičnoj ploči (Super I/O, npr. Nuvoton na ASRock B760M Pro RS).
- **Temperature** procesora, ploče i grafičke kartice, s kratkom krivuljom zadnjih očitanja. CPU i GPU temperatura vide se i u oblačiću ikone u traci.
- **Profili** BIOS, Tiho, Normalno i Puna snaga: po kanalu BIOS, fiksna snaga ili **krivulja** (CPU, GPU ili toplije od njih), s uređivačem krivulje i testom kanala.
- **Zaštite:** pumpa najmanje 60 %, ostali 20 %, iznad zadane temperature 100 %, a pri izlazu, spavanju ili rušenju upravljanje se vraća BIOS-u.
- Treba administratorska prava (drajver PawnIO, isti kao za RAM).

![Ventilatori](docs/screenshots/ventilatori.png)

### WLED (LED trake na mreži)
- **Automatsko otkrivanje** WLED kontrolera (ESP8266/ESP32) preko mDNS-a (`_wled._tcp`), sken lokalne podmreže ili ručni unos adrese. Uređaj se pamti po MAC adresi, pa ga SVITAC nađe i kad dobije novu IP adresu.
- **Prati efekte SVITCA:** boje se šalju u stvarnom vremenu (UDP DNRGB, port 21324, do ~60 FPS). Traka se pojavi na slici na stranici Osvjetljenje i može se premjestiti, okrenuti ili složiti u krug kao i izlazi računala.
- **Traka u pravokutniku (npr. oko stola):** traka se dijeli u sekcije po stranama (broj LED-ica, smjer, preskakanje), pa efekti prate oblik stola. Sekcije se mogu provjeriti bojama na samoj traci.
- **Vlastiti efekt WLED-a:** uključivanje, svjetlina, boja, efekt, paleta, brzina i jačina iz SVITCA (JSON API).
- Pri izlazu se uređaj gasi (ili vraća na svoj efekt), a gasi se i kad se ugase monitori. Nakon rušenja programa WLED se sam vrati na svoj efekt za 2 s.

![WLED](docs/screenshots/wled.png)

### Lampe iz Home Assistanta
- **Izravno preko REST API-ja:** adresa HA i dugotrajni pristupni token, bez dodataka u HA. Token se sprema šifriran.
- **Odabir lampi:** popis svih `light.*` entiteta, kvačicom biraš koje prate temu SVITCA.
- **Statične boje teme:** svaka lampa dobiva boju iz trenutnog efekta (ili stalnu Boju 1–8) i svjetlinu profila. Pozivi `light.turn_on` su ograničeni (najviše jedan po lampi svakih 1,5 s), pa radi i s Tuya lampama preko oblaka.
- Pri izlazu se lampe vraćaju u stanje od prije SVITCA (ili gase), a gase se i kad se ugase monitori.

![Lampe](docs/screenshots/lampe.png)

### Google Home (Matter)
- **SVITAC kao Matter uređaj:** stranica *Google Home* pokrene mali most (`svitac-matter.exe`, [matter.js](https://github.com/matter-js/matter.js)) koji se Google Homeu predstavi preko Wi-Fi mreže, bez Home Assistanta i bez Threada.
- **Svjetlo u boji:** paljenje i gašenje sve rasvjete, svjetlina profila i boja („Hey Google, set Svitac to red“). Boja privremeno oboji sve jednom bojom; promjena u SVITCU vraća efekt profila.
- **Efekti kao prekidači:** odabrani efekti (zadano Duga, Disanje, Izmjena boja, Vatra, Aurora, Spektar) su zasebni uređaji s imenom po želji („Hey Google, turn on Vatra“). Efektu se može dati i paleta („turn on Matrix forest“).
- **Palete kao prekidači:** odabrane palete boja su zasebni uređaji koji oboje efekt koji upravo svijetli („turn on Matrix“, pa „turn on Forest“).
- **Uparivanje:** QR kod i ručni kod na stranici, uz gumb za pravilo u vatrozidu. Za testni uređaj treba Matter integracija u [Google Home Developer Consoleu](https://console.home.google.com/) s Vendor ID `0xFFF1` i Product ID `0x8000`.
- U `log.txt` su retci `Matter: …`.

### Video pozadina radne površine (Windows 10 i 11)
- **Video iza ikona:** SVITAC vrti odabrani video (MP4 i drugi formati koje Windows zna pustiti) kao pozadinu radne površine, bez zvuka i u krug.
- **Preko svih ekrana ili svaki zasebno:** jedan video i efekt protežu se preko oba (ili svih) ekrana, ili svaki ekran ima svoj prozor i po želji svoj video. Prikaz: *Popuni* (reže rubove), *Rastegni*, *Cijeli video* ili *Ručno* (povećanje i pomak).
- **Boje prema efektu, uživo:** nijansa, zasićenje, svjetlina i kontrast videa prate odabrani efekt (glavna boja videa postaje boja efekta, disanje diše i pozadinom…), uz obojenje bojom efekta i ručne korekcije. Sve radi pixel shader na grafičkoj kartici, video se ne kodira iznova.
- **Štednja:** pauza dok je igra ili aplikacija preko cijelog zaslona (po želji i kad je prozor maksimiziran) te kad se ugase monitori ili sva rasvjeta.

![Video pozadina](docs/screenshots/pozadina.png)

### ASUS, MSI, Corsair i Razer (nije isprobano na uređajima)
- **ASUS Aura:** USB kontroler na ploči (LED-ice ploče i ARGB headeri) i ENE čipovi na SMBus-u (ploča i memorija).
- **MSI Mystic Light:** cijela ploča dobiva jednu boju iz efekta (USB feature izvještaj, bez trajnog spremanja).
- **Corsair:** Lighting Node Pro / Core i Commander Pro (ARGB kanali s ventilatorima i trakama).
- **Razer Chroma:** tipkovnice, miševi, podloge i ARGB kontroler po retcima matrice.
- Svaka podrška je **po zadanom isključena** (*Postavke → Ostali RGB uređaji*). Nove uređaje traži modul *Postavke → Skeniranje novih uređaja*, gdje biraš što se skenira. **Pri pokretanju se ne skenira ništa ako su uređaji već konfigurirani:** spajaju se samo spremljeni uređaji.
- SMBus se skenira samo na zahtjev i samo na adresama 0x40, 0x4E, 0x4F i 0x70–0x77. Adrese Kingston Fury memorije (0x58–0x67) i SPD (0x50–0x57) se ne diraju, a u SPD se nikad ništa ne upisuje.
- Protokoli su napravljeni prema javnom radu projekata OpenRGB i OpenRazer, ali nisu isprobani na stvarnom hardveru.

### Makroi
- **G1–G5 u tri banke (M1/M2/M3):** 15 makroa po profilu.
- **Radnje G tipki:** umjesto makroa tipka može mijenjati efekte, palete ili 3D scene u krug, odabrati uređaj (brzo zadiše) i dvostrukim pritiskom ga ugasiti ili upaliti, ili mijenjati svjetlinu (pritisak gore, dvostruki pritisak dolje).
- **Makroi tipki miša:** svaka tipka miša G502 X PLUS (osim lijeve i desne) ima svoj makro, neovisno o banci. Tipka ga pokreće kad joj na stranici *Miš* dodijeliš radnju *SVITAC: makro ove tipke*.
- **Stranica po uređajima:** pločica *Tipkovnica* (banke i G1–G5), pločica *Miš* (tipke miša), traka za snimanje i ispod nje veliki prozor sa sadržajem odabranog makroa.
- **Koraci:** tipka ili kombinacija, spusti/otpusti, kašnjenje, upiši tekst (i č/ć/š/đ/ž), pokreni program, **HTTP poziv** (npr. Home Assistant webhook) i **unos vrijednosti**.
- **Varijable:** `{naziv}`, `{naziv:url}`, `{datum}`, `{vrijeme}`, `{clipboard}`, `{status}`, `{odgovor}`.
- **Načini:** jednom, ponavljaj dok je tipka držana, uključi/isključi.
- **Snimanje** iz programa ili izravno s tipkovnice: **MR → utipkaj → G tipka**.

![Makroi](docs/screenshots/makroi.png)

### Profili i ostalo
- **Profili** s automatskim prebacivanjem prema aplikaciji u fokusu (npr. `cs2.exe`).
- **Tray ikona:** otvaranje prozora, brza promjena profila, gašenje osvjetljenja, izlaz.
- **Štednja energije:** kad se monitori ugase, gasi se i sva rasvjeta, a vraća se kad se upale (može se isključiti u Postavkama).
- Pokretanje s Windowsima (u trayu).
- ISO (europski) i ANSI raspored.
- Šest jezika sučelja (hr, en, de, fr, es, it).
- **Pet izgleda sučelja** (*Postavke → Općenito → Izgled*): HUD (izvorni), Staklo (Windows 11), Grafit (uska traka s ikonama), Aurora (izbornik na vrhu, sjaj u bojama palete) i Studio (svijetla tema).

| Staklo | Grafit |
|---|---|
| ![Staklo](docs/screenshots/tema-staklo.png) | ![Grafit](docs/screenshots/tema-grafit.png) |

| Aurora | Studio |
|---|---|
| ![Aurora](docs/screenshots/tema-aurora.png) | ![Studio](docs/screenshots/tema-studio.png) |

| Profili | Postavke |
|---|---|
| ![Profili](docs/screenshots/profili.png) | ![Postavke](docs/screenshots/postavke.png) |

> Snimke zaslona automatski radi GitHub Actions na Windowsima bez spojene tipkovnice, pa piše „Tipkovnica nije spojena“. Profili i makroi na slikama su primjeri.

## Korištenje

- **Logitech G HUB mora biti potpuno zatvoren** (i iz traya). Najbolje ga je deinstalirati ili isključiti njegovo pokretanje s Windowsima, inače preuzima tipkovnicu.
- Tipkovnica mora biti spojena **USB kabelom**.
- Kad zatvoriš SVITAC (Izlaz u trayu), sva rasvjeta ostaje ugašena (može se isključiti u *Postavke → Općenito*).
- Postavke su u `%APPDATA%\SVITAC\settings.json`, a dnevnik u `log.txt` u istoj mapi. Pri prvom pokretanju v2.0.0 postavke, profili i makroi iz stare mape `%APPDATA%\G815Studio` sami se kopiraju, a pokretanje s Windowsima prebacuje se na novo ime. Stari `G815Studio.exe` možeš obrisati.

## Ako neka tipka ne svijetli ispravno

Ako neka tipka ne reagira, idi u **Postavke → Ispitivač i ispravak zona**:

1. Na popisu odaberi tipku.
2. Uključi *Automatski prolaz* ili koristi gumbe *Prethodna / Sljedeća slobodna*.
3. Kad tipka zasvijetli bijelo, klikni **Pridruži**.

## Izrada (build)

1. Instaliraj [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
2. Pokreni `build.bat`.
3. Gotov program je `publish\SVITAC.exe`.

Za Google Home most treba još [Node.js 22](https://nodejs.org/): u mapi `matter` pokreni `npm ci` i `node build.mjs` prije `build.bat` (bez toga SVITAC radi, samo bez stranice Google Home). Vidi [matter/README.md](matter/README.md).

Workflow `build.yml` izradi exe na svaki push. Kad se objavi release, sam ga doda releaseu. Workflow `screenshots.yml` osvježava slike u ovom README-u.

## Tehničke bilješke

- Sučelje je WinForms s vlastitim crtanjem (GDI+). Fontovi Chakra Petch, Barlow i JetBrains Mono ugrađeni su u exe (licenca SIL OFL, u `res/fonts`). Prijevodi su u `res/lang/<jezik>.json`, a ključ je hrvatski izvorni tekst.

- Indeksi HID++ značajki otkrivaju se dinamički: 0x8081 per-key osvjetljenje, 0x8100 ugrađeni profili (host način), 0x8010 G tipke, 0x8020 M tipke, 0x8030 MR.
- Miš: ugrađeni profili 0x8100 (čitanje i upis sektora s CRC-CCITT, format profila kao u libratbagu), DPI senzora 0x2201, brzine izvještavanja 0x8060 i baterija 0x1004/0x1000.
- Ventilatori i temperature: [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) 0.9.6 (MPL-2.0) s drajverom PawnIO. Uključeni su samo ploča, procesor i grafička, a memoriju (SMBus) i dalje drži SVITAC. Pri prvom očitanju svi kanali idu u `log.txt`, a puni izvještaj u `ventilatori-izvjestaj.txt`.
- WLED: otkrivanje mDNS PTR upitom za `_wled._tcp.local` na svim mrežnim karticama i provjerom `/json/info`, upravljanje preko `/json/state`, efekti u stvarnom vremenu UDP protokolom DNRGB (do 489 LED-ica po paketu, istek 2 s). Sve ide u `log.txt` s oznakom `WLED:`.
- Video pozadina: prozor iza ikona (Progmanu se pošalje `0x052C`, pa se video smjesti u `WorkerW` iza `SHELLDLL_DefView`; na Windowsu 11 24H2 `WorkerW` je dijete Progmana). Video pušta WPF `MediaElement` na vlastitoj niti, a boje mijenja `ShaderEffect` (ps_2_0, preveden pri pokretanju s `d3dcompiler_47.dll`). Sve ide u `log.txt` s oznakom `Pozadina:`.
- Boje se šalju kao u OpenRGB-u: samo promijenjene tipke, grupirane po boji (do 13 tipki po paketu), bez čekanja potvrde, s commitom na kraju.
- Reaktivni efekti i snimanje koriste globalni hook tipkovnice. On je aktivan samo dok je potreban.
- Makroi šalju scan kodove (SendInput) pa rade i u većini igara. Neke igre s anti-cheatom blokiraju umjetni unos.
