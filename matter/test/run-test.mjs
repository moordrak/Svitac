// Test mosta s pravim Matter kontrolerom (matter.js): uparivanje, svjetlo, svjetlina, boja, efekti
// i stanje koje šalje SVITAC. Pokretanje:
//   node test/run-test.mjs                  (most iz bridge.mjs)
//   node test/run-test.mjs dist\svitac-matter.exe   (gotova exe datoteka)
// Bez IPv6 (Linux kontejner) dodaj --import ./test/fake-ipv4.mjs i varijablu FAKE_IPV4=1.
import { Environment } from "@matter/main";
import { ColorControl, GeneralCommissioning, LevelControl, OnOff } from "@matter/main/clusters";
import { CommissioningController } from "@project-chip/matter.js";
import { spawn } from "node:child_process";
import { mkdtempSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { createInterface } from "node:readline";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url));
const work = mkdtempSync(join(tmpdir(), "svitac-matter-test-"));
const port = 5600 + Math.floor(Math.random() * 300);
const cfgPath = join(work, "config.json");
writeFileSync(cfgPath, JSON.stringify({
    storagePath: join(work, "bridge"), port, passcode: 20202021, discriminator: 3840,
    vendorId: 0xfff1, productId: 0x8000, serial: "svitac-test", lightName: "Svitac",
    effects: [{ id: "Fire", name: "Vatra" }, { id: "Wave", name: "Duga" }, { id: "Matrix@suma", name: "Matrix šuma" }],
    palettes: [{ id: "suma", name: "Šuma" }, { id: "moja-1234abcd-predugi-naziv-za-serijski-broj", name: "Moja paleta s jako dugim imenom koje prelazi granicu" }],
}));

const exe = process.argv[2];
const fake = process.env.FAKE_IPV4 ? ["--import", join(here, "fake-ipv4.mjs")] : [];
const child = exe
    ? spawn(exe, [], { env: { ...process.env, SVITAC_MATTER_CONFIG: cfgPath }, stdio: ["pipe", "pipe", "inherit"] })
    : spawn(process.execPath, [...fake, join(here, "..", "bridge.mjs")], { env: { ...process.env, SVITAC_MATTER_CONFIG: cfgPath }, stdio: ["pipe", "pipe", "inherit"] });

const events = [];
const waiters = [];
createInterface({ input: child.stdout }).on("line", line => {
    if (!line.startsWith("@@")) return;
    const ev = JSON.parse(line.slice(2));
    console.log("most →", JSON.stringify({ ...ev, qrMatrix: ev.qrMatrix ? "…" : undefined }));
    events.push(ev);
    for (const w of [...waiters]) if (w.pred(ev)) { waiters.splice(waiters.indexOf(w), 1); w.resolve(ev); }
});
function waitFor(pred, what, ms = 20000) {
    const found = events.find(pred);
    if (found) return Promise.resolve(found);
    return new Promise((resolve, reject) => {
        const w = { pred, resolve };
        waiters.push(w);
        setTimeout(() => reject(new Error("nije stiglo: " + what)), ms);
    });
}
let failed = false;
function check(cond, what) {
    console.log((cond ? "OK   " : "GREŠKA ") + what);
    if (!cond) failed = true;
}

try {
    const pairing = await waitFor(e => e.ev === "pairing", "pairing", 60000);
    check(pairing.qr?.startsWith("MT:") && pairing.qrMatrix?.length === 21, "QR kod i matrica");
    check(/^\d{11}$/.test(pairing.manual), "ručni kod");
    await waitFor(e => e.ev === "ready", "ready");

    const env = Environment.default;
    env.vars.set("storage.path", join(work, "controller"));
    const c = new CommissioningController({ environment: { environment: env, id: "ctl" }, autoConnect: false, adminFabricLabel: "test" });
    await c.start();
    const nodeId = await c.commissionNode({
        commissioning: { regulatoryLocation: GeneralCommissioning.RegulatoryLocationType.IndoorOutdoor, regulatoryCountryCode: "XX" },
        discovery: { knownAddress: { ip: "127.0.0.1", port, type: "udp" }, identifierData: { longDiscriminator: 3840 } },
        passcode: 20202021,
    });
    await waitFor(e => e.ev === "pairing" && e.commissioned, "uparen");
    check(true, "uparivanje");
    const node = await c.getNode(nodeId);
    if (!node.isConnected) node.connect();
    if (!node.initialized) await node.events.initialized;
    const kids = node.getDevices()[0].getChildEndpoints();
    check(kids.length === 6, "most ima 6 uređaja (svjetlo + 3 efekta + 2 palete)");
    const [light, fire, wave, matrixSuma, suma] = kids;
    const opts = { transitionTime: 0, optionsMask: {}, optionsOverride: {} };

    await light.getClusterClient(OnOff.Complete).on();
    check((await waitFor(e => e.ev === "light", "light")).on === true, "svjetlo upaljeno");
    await light.getClusterClient(LevelControl.Complete).moveToLevelWithOnOff({ level: 127, ...opts });
    check((await waitFor(e => e.ev === "level" && e.value === 127, "level")).value === 127, "svjetlina 127");
    await light.getClusterClient(ColorControl.Complete).moveToHueAndSaturation({ hue: 0, saturation: 254, ...opts });
    const red = await waitFor(e => e.ev === "color" && e.mode === "hs", "boja hs");
    check(red.r === 255 && red.g === 0 && red.b === 0, "boja crvena (hue/sat)");
    await light.getClusterClient(ColorControl.Complete).moveToColorTemperature({ colorTemperatureMireds: 400, ...opts });
    check(!!(await waitFor(e => e.ev === "color" && e.mode === "ct", "boja ct")), "temperatura bijele");
    await fire.getClusterClient(OnOff.Complete).on();
    check((await waitFor(e => e.ev === "effect" && e.id === "Fire", "effect")).on === true, "efekt Vatra upaljen");

    // SVITAC javlja svoje stanje: efekt Duga, plava, svjetlina 200
    child.stdin.write(JSON.stringify({ cmd: "state", on: true, level: 200, r: 0, g: 0, b: 255, effect: "Wave" }) + "\n");
    await new Promise(r => setTimeout(r, 1500));
    check(await wave.getClusterClient(OnOff.Complete).getOnOffAttribute(false) === true, "Duga upaljena iz SVITCA");
    check(await fire.getClusterClient(OnOff.Complete).getOnOffAttribute(false) === false, "Vatra ugašena iz SVITCA");
    check(await light.getClusterClient(LevelControl.Complete).getCurrentLevelAttribute(false) === 200, "svjetlina 200 iz SVITCA");
    check(!events.some(e => e.ev === "effect" && e.id === "Wave"), "stanje iz SVITCA se ne vraća kao naredba");

    // efekt s paletom i prekidač palete
    await matrixSuma.getClusterClient(OnOff.Complete).on();
    check((await waitFor(e => e.ev === "effect" && e.id === "Matrix@suma", "effect Matrix@suma")).on === true, "Matrix u paleti Šuma upaljen");
    await suma.getClusterClient(OnOff.Complete).on();
    check((await waitFor(e => e.ev === "effect" && e.id === "pal:suma", "paleta suma")).on === true, "paleta Šuma upaljena");
    child.stdin.write(JSON.stringify({ cmd: "state", on: true, level: 200, r: 0, g: 0, b: 255, active: ["Wave", "pal:suma"] }) + "\n");
    await new Promise(r => setTimeout(r, 1500));
    check(await wave.getClusterClient(OnOff.Complete).getOnOffAttribute(false) === true, "Duga upaljena (active)");
    check(await suma.getClusterClient(OnOff.Complete).getOnOffAttribute(false) === true, "Šuma upaljena (active)");
    check(await matrixSuma.getClusterClient(OnOff.Complete).getOnOffAttribute(false) === false, "Matrix šuma ugašen (active)");
    const { BridgedDeviceBasicInformation } = await import("@matter/main/clusters");
    const label = await suma.getClusterClient(BridgedDeviceBasicInformation.Cluster).getNodeLabelAttribute(false);
    check(label === "Šuma", "ime prekidača palete je „Šuma“");
    await c.close();
} catch (e) {
    console.error(e);
    failed = true;
}
child.stdin.end();
await new Promise(r => setTimeout(r, 1500));
child.kill();
console.log(failed ? "TEST NIJE PROŠAO" : "TEST PROŠAO");
process.exit(failed ? 1 : 0);
