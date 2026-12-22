// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

// Loads the built UI module outside the game with stand-ins for the game's modules and registers it.
// Finds errors at load time (the game shows none, the AVO button is just missing).
// Usage: node tools/load-test.mjs <path to AdvancedVehicleOptions.mjs>
import { pathToFileURL } from "url";
import { resolve } from "path";

const anything = () => new Proxy(function () {}, { get: (_, key) => (key === Symbol.toPrimitive ? () => "" : anything()), apply: () => anything() });
globalThis.window = globalThis;
globalThis.document ??= { currentScript: null, getElementsByTagName: () => [] };
for (const name of ["react", "react-dom", "cs2/api", "cs2/l10n", "cs2/modding", "cs2/ui", "cs2/bindings", "cs2/input", "cs2/utils", "React", "ReactDOM"]) {
    globalThis[name] = anything();
}

const parts = [];
const registry = { append: (slot) => parts.push(slot), extend: (path) => parts.push(path) };
const module = await import(pathToFileURL(resolve(process.argv[2])).href);
module.default(registry);
// AVO button (top left and Universal Mods menu), AVO window, info section, compatibility warning in the menu and in the city.
if (parts.length !== 6) {
    throw new Error(`expected 6 registered parts, got ${parts.length}`);
}

console.log("LOAD_OK", parts.length, "parts registered");
