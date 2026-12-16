#!/usr/bin/env node
// Checks the plugin manifest inside the built release zip before it is uploaded.
// Usage: node tools/release/check-plugin-zip.js [path/to/latest.zip]   exit 0 = ok, 1 = mismatch, 2 = cannot read

const { spawnSync } = require("child_process");
const fs = require("fs");
const path = require("path");

const root = path.resolve(__dirname, "..", "..");
const expectedInternalName = "Echosync";
// Must equal the RepoUrl of the pluginmaster entry character for character (rules/dalamud-release.md).
const expectedRepoUrl = "https://github.com/RenNagasaki/Echosync";
const zipPath = path.resolve(process.argv[2] ?? path.join(root, "Echosync", "bin", "x64", "Release", "Echosync", "latest.zip"));
const byteOrderMark = String.fromCharCode(0xfeff);

function fail(code, message) {
  console.error(`check-plugin-zip: ${message}`);
  process.exit(code);
}

if (!fs.existsSync(zipPath)) fail(2, `zip not found: ${zipPath}`);

const csproj = fs.readFileSync(path.join(root, "Echosync", "Echosync.csproj"), "utf8");
const versionMatch = csproj.match(/<Version>([^<]+)<\/Version>/);
if (!versionMatch) fail(2, "no <Version> in Echosync/Echosync.csproj");
const expectedVersion = versionMatch[1].trim();

const unzip = spawnSync("unzip", ["-p", zipPath, `${expectedInternalName}.json`], { encoding: "utf8" });
if (unzip.error) fail(2, `unzip not runnable: ${unzip.error.message}`);
if (unzip.status !== 0 || !unzip.stdout) fail(2, `${expectedInternalName}.json missing in ${zipPath}`);

let manifest;
try {
  const text = unzip.stdout.startsWith(byteOrderMark) ? unzip.stdout.slice(1) : unzip.stdout;
  manifest = JSON.parse(text);
} catch (e) {
  fail(2, `${expectedInternalName}.json is not valid JSON: ${e.message}`);
}

const checks = [
  ["InternalName", manifest.InternalName, expectedInternalName],
  ["AssemblyVersion", manifest.AssemblyVersion, expectedVersion],
  ["RepoUrl", manifest.RepoUrl, expectedRepoUrl],
];

console.log(`zip:             ${zipPath}`);
let ok = true;
for (const [field, actual, expected] of checks) {
  const match = actual === expected;
  ok = ok && match;
  console.log(`${(field + ":").padEnd(17)}${actual ?? "(missing)"}${match ? "" : `  MISMATCH, expected ${expected}`}`);
}
const apiLevel = manifest.DalamudApiLevel;
const apiOk = Number.isInteger(apiLevel);
ok = ok && apiOk;
console.log(`DalamudApiLevel: ${apiLevel ?? "(missing)"}${apiOk ? "" : "  MISMATCH, expected an integer"}`);

// Dalamud ships Lumina; a second copy in the plugin would load beside it (echodata references it with PrivateAssets=all).
const listing = spawnSync("unzip", ["-Z1", zipPath], { encoding: "utf8" });
if (listing.status !== 0) fail(2, `cannot list ${zipPath}`);
const bundledLumina = listing.stdout.split(/\r?\n/).filter((entry) => /(^|\/)Lumina[^/]*\.dll$/i.test(entry));
const luminaOk = bundledLumina.length === 0;
ok = ok && luminaOk;
console.log(`Lumina*.dll:     ${luminaOk ? "none" : `${bundledLumina.join(", ")}  MISMATCH, must not be bundled`}`);

if (!ok) fail(1, "zip does not match, do not upload this zip");
console.log("check-plugin-zip: ok");
