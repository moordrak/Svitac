// SVITAC Matter most (bridge): SVITAC se predstavlja Google Homeu (i ostalim Matter kontrolerima)
// kao Matter most s jednim svjetlom u boji i po jednim prekidačem za svaki odabrani efekt.
//
// Pokreće ga SVITAC.exe kao pomoćni proces. Razgovor ide preko stdin/stdout, redak po redak:
//   stdout: "@@" + JSON  → događaj za SVITAC (sve ostalo na stdout/stderr je log)
//   stdin:  JSON         → naredba od SVITCA
// Kad se stdin zatvori (SVITAC je izašao ili se srušio), most se uredno gasi.
//
// Konfiguracija: JSON datoteka čija je putanja u varijabli okoline SVITAC_MATTER_CONFIG.

import { Endpoint, Environment, Logger, ServerNode, VendorId } from "@matter/main";
import { BridgedDeviceBasicInformationServer } from "@matter/main/behaviors/bridged-device-basic-information";
import { ColorControlServer } from "@matter/main/behaviors/color-control";
import { ExtendedColorLightDevice } from "@matter/main/devices/extended-color-light";
import { OnOffPlugInUnitDevice } from "@matter/main/devices/on-off-plug-in-unit";
import { AggregatorEndpoint } from "@matter/main/endpoints/aggregator";
import { QrCode } from "@matter/main/types";
import { createHash } from "node:crypto";
import { readFileSync } from "node:fs";
import { networkInterfaces } from "node:os";
import { createInterface } from "node:readline";

// ------------------------------------------------------------------ log i poruke

Logger.format = "plain";
Logger.level = process.env.SVITAC_MATTER_DEBUG ? "debug" : "notice";
Logger.log = (_level, text) => process.stderr.write(text + "\n");

function emit(obj) {
    process.stdout.write("@@" + JSON.stringify(obj) + "\n");
}
function log(msg) {
    emit({ ev: "log", msg });
}

// neočekivana greška: javi SVITCU i izađi (SVITAC most ponovno pokrene)
function fatal(e) {
    emit({ ev: "error", fatal: true, msg: String(e?.stack ?? e) });
    setTimeout(() => process.exit(1), 200);
}
process.on("uncaughtException", fatal);
process.on("unhandledRejection", fatal);

// ------------------------------------------------------------------ konfiguracija

const cfgPath = process.env.SVITAC_MATTER_CONFIG;
if (!cfgPath) {
    emit({ ev: "error", msg: "SVITAC_MATTER_CONFIG nije postavljen" });
    process.exit(2);
}
const cfg = JSON.parse(readFileSync(cfgPath, "utf8"));
// spremište matter.js (fabrics, ključevi…) u SVITAC mapi, ne u %APPDATA%\matter
Environment.default.vars.set("storage.path", cfg.storagePath);

// mrežni adapteri: popis za SVITAC (dijagnostika i izbor), a po želji most radi samo na jednom
// (npr. kad VirtualBox ili VPN adapteri zbune Google Home)
const nets = Object.entries(networkInterfaces())
    .filter(([, infos]) => infos?.length && !infos[0].internal)
    .map(([name, infos]) => ({
        name,
        ipv4: infos.filter(i => i.family === "IPv4" || i.family === 4).map(i => i.address),
        ipv6: infos.filter(i => i.family === "IPv6" || i.family === 6).map(i => i.address),
    }));
emit({ ev: "interfaces", list: nets });
if (cfg.networkInterface) {
    if (nets.some(n => n.name === cfg.networkInterface)) {
        Environment.default.vars.set("mdns.networkInterface", cfg.networkInterface);
        log(`samo adapter "${cfg.networkInterface}"`);
    } else {
        log(`adapter "${cfg.networkInterface}" ne postoji, koristim sve`);
    }
}

const lightName = cfg.lightName || "Svitac";
const effects = Array.isArray(cfg.effects) ? cfg.effects : [];
// palete (2.16.0+): prekidač primijeni paletu na efekt koji upravo svijetli
const palettes = Array.isArray(cfg.palettes) ? cfg.palettes : [];
const serial = cfg.serial || "svitac";

// QR kod za uparivanje kao matrica 21×21 ("1" = tamni modul), da ga SVITAC nacrta bez vlastitog QR kodera.
// matter.js ga vraća kao tekst od polublokova (svijetlo na tamnom), pa se ovdje rastavi natrag u module.
function qrMatrix(text) {
    const lines = QrCode.encode(text).split("\n").slice(1, 12);
    const rows = [];
    for (const line of lines) {
        const chars = [...line].slice(1, 22);
        const top = [], bottom = [];
        for (const ch of chars) {
            const t = ch === "\u2588" || ch === "\u2580"; // gornja polovica svijetla
            const b = ch === "\u2588" || ch === "\u2584"; // donja polovica svijetla
            top.push(t ? "0" : "1");
            bottom.push(b ? "0" : "1");
        }
        rows.push(top.join(""), bottom.join(""));
    }
    return rows.slice(0, 21);
}

// ------------------------------------------------------------------ boje

const clamp01 = v => (v < 0 ? 0 : v > 1 ? 1 : v);
const to255 = v => Math.round(clamp01(v) * 255);

function hsvToRgb(h, s, v) {
    h = ((h % 1) + 1) % 1;
    const i = Math.floor(h * 6), f = h * 6 - i;
    const p = v * (1 - s), q = v * (1 - f * s), t = v * (1 - (1 - f) * s);
    const [r, g, b] = [[v, t, p], [q, v, p], [p, v, t], [p, q, v], [t, p, v], [v, p, q]][i % 6];
    return { r: to255(r), g: to255(g), b: to255(b) };
}

function rgbToHsv(r, g, b) {
    r /= 255; g /= 255; b /= 255;
    const max = Math.max(r, g, b), min = Math.min(r, g, b), d = max - min;
    let h = 0;
    if (d > 0) {
        if (max === r) h = ((g - b) / d) % 6;
        else if (max === g) h = (b - r) / d + 2;
        else h = (r - g) / d + 4;
        h /= 6;
        if (h < 0) h += 1;
    }
    return { h, s: max === 0 ? 0 : d / max, v: max };
}

// CIE 1931 xy → sRGB (najsvjetlija boja te nijanse)
function xyToRgb(x, y) {
    if (y <= 0) return { r: 255, g: 255, b: 255 };
    const Y = 1, X = (Y / y) * x, Z = (Y / y) * (1 - x - y);
    let r = X * 3.2406 - Y * 1.5372 - Z * 0.4986;
    let g = -X * 0.9689 + Y * 1.8758 + Z * 0.0415;
    let b = X * 0.0557 - Y * 0.204 + Z * 1.057;
    const gamma = c => (c <= 0.0031308 ? 12.92 * c : 1.055 * Math.pow(c, 1 / 2.4) - 0.055);
    r = Math.max(0, r); g = Math.max(0, g); b = Math.max(0, b);
    const m = Math.max(r, g, b, 1e-9);
    return { r: to255(gamma(r / m)), g: to255(gamma(g / m)), b: to255(gamma(b / m)) };
}

function rgbToXy(r8, g8, b8) {
    const lin = c => { c /= 255; return c <= 0.04045 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4); };
    const r = lin(r8), g = lin(g8), b = lin(b8);
    const X = r * 0.4124 + g * 0.3576 + b * 0.1805;
    const Y = r * 0.2126 + g * 0.7152 + b * 0.0722;
    const Z = r * 0.0193 + g * 0.1192 + b * 0.9505;
    const s = X + Y + Z;
    return s <= 0 ? { x: 0.3127, y: 0.329 } : { x: X / s, y: Y / s };
}

// temperatura bijele (mireds) → RGB (približno, Tanner Helland)
function miredsToRgb(mireds) {
    const t = Math.max(1000, Math.min(40000, 1e6 / Math.max(1, mireds))) / 100;
    let r, g, b;
    if (t <= 66) {
        r = 255;
        g = 99.4708025861 * Math.log(t) - 161.1195681661;
        b = t <= 19 ? 0 : 138.5177312231 * Math.log(t - 10) - 305.0447927307;
    } else {
        r = 329.698727446 * Math.pow(t - 60, -0.1332047592);
        g = 288.1221695283 * Math.pow(t - 60, -0.0755148492);
        b = 255;
    }
    const c = v => Math.round(Math.max(0, Math.min(255, v)));
    return { r: c(r), g: c(g), b: c(b) };
}

// (sve je u main(), jer jedna exe datoteka (Node SEA) ne podržava await na vrhu modula)
async function main() {
    // ------------------------------------------------------------------ čvor i uređaji

    const server = await ServerNode.create({
        id: "svitac",
        network: { port: cfg.port || 5540 },
        commissioning: { passcode: cfg.passcode, discriminator: cfg.discriminator },
        productDescription: { name: "SVITAC", deviceType: AggregatorEndpoint.deviceType },
        basicInformation: {
            vendorName: "SVITAC",
            vendorId: VendorId(cfg.vendorId ?? 0xfff1),
            productName: "SVITAC",
            productLabel: "RGB most",
            nodeLabel: "SVITAC",
            hardwareVersion: 1,
            hardwareVersionString: "1",
            productId: cfg.productId ?? 0x8000,
            serialNumber: serial,
            uniqueId: `${serial}-node`,
            softwareVersion: cfg.softwareVersion ?? 1,
            softwareVersionString: cfg.softwareVersionString ?? "1",
        },
    });

    const aggregator = new Endpoint(AggregatorEndpoint, { id: "aggregator" });
    await server.add(aggregator);

    const ColorServer = ColorControlServer.with("HueSaturation", "Xy", "ColorTemperature").alter({
        attributes: { remainingTime: { optional: false } },
    });

    const light = new Endpoint(ExtendedColorLightDevice.with(BridgedDeviceBasicInformationServer, ColorServer), {
        id: "light",
        bridgedDeviceBasicInformation: {
            nodeLabel: lightName,
            productName: "SVITAC",
            productLabel: lightName,
            serialNumber: `${serial}-light`,
            uniqueId: `${serial}-light-u`,
            reachable: true,
        },
        levelControl: { minLevel: 1, maxLevel: 254, currentLevel: 254 },
        colorControl: {
            colorTempPhysicalMinMireds: 153,
            colorTempPhysicalMaxMireds: 500,
            coupleColorTempToLevelMinMireds: 153,
            startUpColorTemperatureMireds: 370,
            colorTemperatureMireds: 370,
            colorMode: 2,
            enhancedColorMode: 2,
        },
    });
    await aggregator.add(light);

    // svaki efekt (ili efekt s paletom, npr. "Matrix@suma") i svaka paleta ("pal:suma") je zaseban prekidač
    const effectEndpoints = new Map();
    const usedIds = new Set();
    // Matter ograničava duljinu u bajtovima (UTF-8), a ne u znakovima
    const cut = (v, max) => { let t = String(v); while (Buffer.byteLength(t, "utf8") > max) t = t.slice(0, -1); return t; };
    const slug = v => String(v).toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "");
    async function addSwitch(id, name, prefix, part, productName) {
        if (effectEndpoints.has(id)) return;
        // id endpointa ostaje isti kao do sada (fx-wave), da Home Assistant zadrži postojeće entitete
        let epId = `${prefix}-${slug(part)}`;
        for (let n = 2; usedIds.has(epId); n++) epId = `${prefix}-${slug(part)}-${n}`;
        usedIds.add(epId);
        // serijski broj i uniqueId smiju imati najviše 32 znaka; predugi dobiju kratki sažetak
        const fit = (v, tag) => v.length <= 32 ? v : `${serial}-${tag}-${createHash("sha1").update(v).digest("hex").slice(0, 8)}`.slice(0, 32);
        const ep = new Endpoint(OnOffPlugInUnitDevice.with(BridgedDeviceBasicInformationServer), {
            id: epId,
            bridgedDeviceBasicInformation: {
                // nodeLabel je ime koje Google Home i Home Assistant pokažu (i koje se izgovara)
                nodeLabel: cut(name, 32),
                productName,
                productLabel: cut(name, 64),
                serialNumber: fit(`${serial}-${prefix}-${part}`, prefix),
                uniqueId: fit(`${serial}-${prefix}-${part}-u`, prefix + "u"),
                reachable: true,
            },
        });
        await aggregator.add(ep);
        effectEndpoints.set(id, ep);
    }
    for (const fx of effects) {
        // id "Matrix" daje fx-matrix (kao do sada), "Matrix@suma" daje fx-matrix-suma
        await addSwitch(String(fx.id), fx.name, "fx", String(fx.id), "SVITAC efekt");
    }
    for (const p of palettes) {
        await addSwitch(`pal:${p.id}`, p.name, "pal", p.id, "SVITAC paleta");
    }

    // ------------------------------------------------------------------ Matter → SVITAC

    // dok SVITAC postavlja stanje (naredba "state"), promjene se ne šalju natrag
    let applying = 0;

    light.events.onOff.onOff$Changed.on(value => {
        if (!applying) emit({ ev: "light", on: !!value });
    });

    let levelTimer = null;
    light.events.levelControl.currentLevel$Changed.on(() => {
        if (applying) return;
        // prijelazi (transition) mijenjaju razinu više puta u sekundi; šalje se najviše svakih 150 ms
        if (levelTimer) return;
        levelTimer = setTimeout(() => {
            levelTimer = null;
            const lvl = light.state.levelControl.currentLevel ?? 254;
            emit({ ev: "level", value: lvl });
        }, 150);
    });

    let colorTimer = null;
    function colorChanged() {
        if (applying || colorTimer) return;
        colorTimer = setTimeout(() => {
            colorTimer = null;
            const cc = light.state.colorControl;
            let rgb, mode;
            switch (cc.colorMode) {
                case 0: // CurrentHueAndCurrentSaturation
                    mode = "hs";
                    rgb = hsvToRgb((cc.currentHue ?? 0) / 254, (cc.currentSaturation ?? 0) / 254, 1);
                    break;
                case 1: // CurrentXAndCurrentY
                    mode = "xy";
                    rgb = xyToRgb((cc.currentX ?? 0) / 65536, (cc.currentY ?? 0) / 65536);
                    break;
                default: // ColorTemperatureMireds
                    mode = "ct";
                    rgb = miredsToRgb(cc.colorTemperatureMireds ?? 370);
                    break;
            }
            emit({ ev: "color", mode, ...rgb, mireds: mode === "ct" ? cc.colorTemperatureMireds : undefined });
        }, 150);
    }
    light.events.colorControl.colorMode$Changed.on(colorChanged);
    light.events.colorControl.currentHue$Changed.on(colorChanged);
    light.events.colorControl.currentSaturation$Changed.on(colorChanged);
    light.events.colorControl.currentX$Changed.on(colorChanged);
    light.events.colorControl.currentY$Changed.on(colorChanged);
    light.events.colorControl.colorTemperatureMireds$Changed.on(colorChanged);

    for (const [id, ep] of effectEndpoints) {
        ep.events.onOff.onOff$Changed.on(value => {
            if (!applying) emit({ ev: "effect", id, on: !!value });
        });
    }

    light.events.identify.startIdentifying.on(() => emit({ ev: "identify", on: true }));
    light.events.identify.stopIdentifying.on(() => emit({ ev: "identify", on: false }));

    // ------------------------------------------------------------------ uparivanje

    function pairingInfo() {
        const commissioned = server.lifecycle.isCommissioned;
        const codes = server.state.commissioning.pairingCodes;
        const fabrics = Object.values(server.state.commissioning.fabrics ?? {}).map(f => ({
            index: f.fabricIndex,
            vendorId: f.rootVendorId,
            label: f.label,
        }));
        emit({
            ev: "pairing",
            commissioned,
            qr: codes.qrPairingCode,
        qrMatrix: qrMatrix(codes.qrPairingCode),
            manual: codes.manualPairingCode,
            fabrics,
        });
    }

    server.lifecycle.commissioned.on(() => { log("uparen s kontrolerom"); pairingInfo(); });
    server.lifecycle.decommissioned.on(() => { log("sva uparivanja uklonjena"); pairingInfo(); });
    server.events.commissioning?.fabricsChanged?.on?.(() => pairingInfo());
    server.lifecycle.online.on(() => { log("na mreži"); pairingInfo(); });
    server.lifecycle.offline.on(() => log("izvan mreže"));

    // ------------------------------------------------------------------ SVITAC → Matter

    async function applyState(s) {
        applying++;
        try {
            if (s.on !== undefined || s.level !== undefined) {
                const patch = {};
                if (s.level !== undefined) patch.levelControl = { currentLevel: Math.max(1, Math.min(254, s.level | 0)) };
                if (s.on !== undefined) patch.onOff = { onOff: !!s.on };
                await light.set(patch);
            }
            if (s.r !== undefined) {
                const cc = light.state.colorControl;
                const hsv = rgbToHsv(s.r, s.g, s.b);
                const xy = rgbToXy(s.r, s.g, s.b);
                const hue = Math.round(hsv.h * 254), sat = Math.round(hsv.s * 254);
                const x = Math.round(xy.x * 65536), y = Math.round(xy.y * 65536);
                if (cc.currentHue !== hue || cc.currentSaturation !== sat || cc.currentX !== x || cc.currentY !== y) {
                    await light.set({
                        colorControl: {
                            currentHue: hue, currentSaturation: sat,
                            currentX: Math.min(65279, x), currentY: Math.min(65279, y),
                            colorMode: 0, enhancedColorMode: 0,
                        },
                    });
                }
            }
            if (Array.isArray(s.active) || s.effect !== undefined) {
                // "active" = popis prekidača koji su upaljeni (efekti i palete); "effect" = stari oblik (samo efekt)
                const active = new Set(Array.isArray(s.active) ? s.active.map(String) : [s.effect]);
                for (const [id, ep] of effectEndpoints) {
                    const want = active.has(id);
                    if (ep.state.onOff.onOff !== want) await ep.set({ onOff: { onOff: want } });
                }
            }
        } catch (e) {
            emit({ ev: "error", msg: "stanje: " + String(e?.message ?? e) });
        } finally {
            applying--;
        }
    }

    let closing = false;
    async function shutdown(code) {
        if (closing) return;
        closing = true;
        try {
            await server.close();
        } catch {
            // gašenje ne smije zapeti
        }
        process.exit(code);
    }

    // naredbe se izvode redom (svaka čeka prethodnu)
    let queue = Promise.resolve();
    const rl = createInterface({ input: process.stdin });
    rl.on("line", line => {
        line = line.trim();
        if (!line) return;
        let msg;
        try {
            msg = JSON.parse(line);
        } catch {
            return;
        }
        queue = queue.then(async () => {
            switch (msg.cmd) {
                case "state": await applyState(msg); break;
                case "pairing": pairingInfo(); break;
                case "open-window":
                    // novi prozor za uparivanje (npr. drugi kontroler uz Google Home)
                    try {
                        await server.act(agent => agent.commissioning?.openBasicCommissioningWindow?.());
                    } catch (e) { emit({ ev: "error", msg: "prozor: " + String(e?.message ?? e) }); }
                    pairingInfo();
                    break;
                case "quit": await shutdown(0); break;
            }
        });
    });
    rl.on("close", () => shutdown(0));
    process.on("SIGINT", () => shutdown(0));
    process.on("SIGTERM", () => shutdown(0));

    await server.start();
    emit({ ev: "ready", effects: [...effectEndpoints.keys()] });
    pairingInfo();
}

main().catch(fatal);
