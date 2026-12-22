// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

// Compares the texts in the code with AdvancedVehicleOptions/Translations/*.csv: missing or unused keys, English texts
// in the UI code that differ from en-EN.csv, and placeholders ({0} ...) a translation lost.
// Usage: node UI/tools/check-texts.mjs
import { readdirSync, readFileSync } from "fs";
import { dirname, join } from "path";
import { fileURLToPath } from "url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..", "..");
const mod = join(root, "AdvancedVehicleOptions");
const errors = [];
const read = (path) => readFileSync(path, "utf8").replace(/^\uFEFF/, "").replace(/\r\n/g, "\n");
const unquote = (text) => JSON.parse(`"${text}"`);

const readCsv = (file) => {
    const texts = new Map();
    const row = /"((?:[^"]|"")*)","((?:[^"]|"")*)"(?:,"((?:[^"]|"")*)")?\n/y;
    const content = read(join(mod, "Translations", file)).trimEnd() + "\n";
    while (row.lastIndex < content.length) {
        const at = row.lastIndex;
        const m = row.exec(content);
        if (!m) {
            errors.push(`${file}: unreadable line: ${content.substring(at, at + 80)}`);
            break;
        }
        if (texts.has(m[1])) errors.push(`${file}: ${m[1]} twice`);
        texts.set(m[1], m[2].replace(/""/g, '"'));
    }
    return texts;
};

const english = readCsv("en-EN.csv");
const used = new Set();
const use = (key, text, where) => {
    used.add(key);
    if (!english.has(key)) errors.push(`${where}: ${key} is missing in en-EN.csv`);
    else if (text !== undefined && english.get(key) !== text) errors.push(`${where}: ${key} is "${text}" in the code but "${english.get(key)}" in en-EN.csv`);
};

// UI: t("KEY", "English text") and the tables for composed keys.
const STRING = '"((?:[^"\\\\]|\\\\.)*)"';
const uiFolder = join(root, "UI", "src", "mods");
const upper = (text) => text.toUpperCase().replace(/ /g, "_");
let ui = "";
for (const file of readdirSync(uiFolder).filter((f) => /\.tsx?$/.test(f))) {
    const source = read(join(uiFolder, file));
    ui += source;
    for (const m of source.matchAll(new RegExp(`\\bt1?\\(\\s*"([A-Z0-9_]+)",\\s*${STRING}`, "g"))) use(m[1], unquote(m[2]), file);
}
const table = (name) => {
    const start = ui.indexOf(`const ${name}`);
    if (start < 0) errors.push(`table ${name} not found`);
    return ui.substring(start, ui.indexOf("\n};", start));
};
const entries = (name) => [...table(name).matchAll(new RegExp(`^\\s+(\\w+):\\s*\\[?${STRING}`, "gm"))].map((m) => [m[1], unquote(m[2])]);
for (const [name, prefix] of [["STATUS_TEXT", "STATUS_"], ["GROUP_TEXT", "GROUP_"], ["KIND_NAMES", "KIND_"], ["FIELD_TEXT", "FIELD_"]]) {
    for (const [key, text] of entries(name)) use(prefix + key.toUpperCase(), text, name);
}
for (const [, label, unit] of table("CAPACITY_TEXT").matchAll(/\["([^"]+)", "([^"]+)"\]/g)) {
    use("FIELD_" + upper(label), label, "CAPACITY_TEXT");
    use("UNIT_" + upper(unit), unit, "CAPACITY_TEXT");
}
for (const [key, text] of entries("FIELD_HINT")) use(key + "_HINT", text, "FIELD_HINT");
for (const size of ["Small", "Medium", "Large"]) use("SIZE_" + size.toUpperCase(), size, "size class");

// C#: Localization.Get("KEY"), the options page and the categories.
for (const file of readdirSync(mod, { recursive: true }).filter((f) => f.endsWith(".cs") && !/^(obj|bin)[\\/]/.test(f))) {
    for (const m of read(join(mod, file)).matchAll(/Localization\.(?:Get|English|Id)\("([A-Z0-9_]+)"/g)) use(m[1], undefined, file);
}
for (const m of read(join(mod, "Localization.cs")).matchAll(/^\s+\["(\w+)"\] = new/gm)) use(m[1], undefined, "Localization.cs");
const categories = read(join(mod, "Data", "VehicleInfo.cs")).match(/enum VehicleCategory\s*\{([^}]*)\}/)[1].match(/\w+/g);
for (const c of categories) use("CATEGORY_" + c, undefined, "VehicleCategory");

for (const key of english.keys()) if (!used.has(key)) errors.push(`en-EN.csv: ${key} is not used`);

const placeholders = (text) => [...new Set(text.match(/\{\d\}/g) ?? [])].sort().join("");
const files = readdirSync(join(mod, "Translations")).filter((f) => f.endsWith(".csv") && f !== "en-EN.csv");
for (const file of files) {
    for (const [key, text] of readCsv(file)) {
        if (!english.has(key)) errors.push(`${file}: ${key} is not in en-EN.csv`);
        else if (text && placeholders(text) !== placeholders(english.get(key))) errors.push(`${file}: ${key} has other placeholders: ${text}`);
    }
}

if (errors.length > 0) {
    console.error(errors.join("\n"));
    console.error(`TEXTS_FAILED ${errors.length} problem(s)`);
    process.exit(1);
}
console.log(`TEXTS_OK ${english.size} texts, ${files.length} translation(s)`);
