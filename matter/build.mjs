// Izrada svitac-matter.exe: jedna izvršna datoteka (Node SEA) s matter.js mostom unutra,
// pa komprimirana u ../third_party/matter/svitac-matter.exe.br koju SVITAC.csproj ugradi u SVITAC.exe.
//   1) esbuild spoji bridge.mjs i matter.js u jednu CommonJS datoteku
//   2) node --experimental-sea-config napravi blob
//   3) kopija node(.exe) + postject ubaci blob
//   4) Brotli kompresija (SVITAC je pri prvom pokretanju raspakira u %LOCALAPPDATA%\SVITAC\matter)
import { build } from "esbuild";
import { execFileSync } from "node:child_process";
import { copyFileSync, mkdirSync, readFileSync, rmSync, statSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { brotliCompressSync, constants } from "node:zlib";

const here = dirname(fileURLToPath(import.meta.url));
const dist = join(here, "dist");
const win = process.platform === "win32";
const exe = join(dist, win ? "svitac-matter.exe" : "svitac-matter");
const out = join(here, "..", "third_party", "matter", "svitac-matter.exe.br");

rmSync(dist, { recursive: true, force: true });
mkdirSync(dist, { recursive: true });

await build({
    entryPoints: [join(here, "bridge.mjs")],
    bundle: true,
    platform: "node",
    target: "node22",
    format: "cjs",
    outfile: join(dist, "bridge.cjs"),
    external: ["bun:sqlite"],
    logLevel: "warning",
});

const seaConfig = join(dist, "sea.json");
writeFileSync(seaConfig, JSON.stringify({
    main: join(dist, "bridge.cjs"),
    output: join(dist, "sea.blob"),
    disableExperimentalSEAWarning: true,
    useCodeCache: false,
}));
execFileSync(process.execPath, ["--experimental-sea-config", seaConfig], { stdio: "inherit" });

copyFileSync(process.execPath, exe);
if (win) {
    // potpis node.exe više ne vrijedi nakon ubacivanja; signtool nije uvijek dostupan, pa je to samo pokušaj
    try { execFileSync("signtool", ["remove", "/s", exe], { stdio: "ignore" }); } catch { /* nije bitno */ }
}
const postject = join(here, "node_modules", "postject", "dist", "cli.js");
execFileSync(process.execPath, [postject, exe, "NODE_SEA_BLOB", join(dist, "sea.blob"),
    "--sentinel-fuse", "NODE_SEA_FUSE_fce680ab2cc467b6e072b8b5df1996b2", "--overwrite"], { stdio: "inherit" });

if (process.argv.includes("--no-pack")) process.exit(0);
mkdirSync(dirname(out), { recursive: true });
const raw = readFileSync(exe);
const packed = brotliCompressSync(raw, {
    params: {
        [constants.BROTLI_PARAM_QUALITY]: 9,
        [constants.BROTLI_PARAM_LGWIN]: 24,
        [constants.BROTLI_PARAM_SIZE_HINT]: raw.length,
    },
});
writeFileSync(out, packed);
console.log(`svitac-matter: ${(statSync(exe).size / 1e6).toFixed(1)} MB → ${(packed.length / 1e6).toFixed(1)} MB (${out})`);
