// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

import { bindValue, useValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";

/** Kilometres per mile. */
const KM_PER_MILE = 1.609344;

/** Feet per metre. */
const FEET_PER_METRE = 3.28084;

/** UnitSystem.Freedom of the game (the number, so nothing depends on the enum being exported at runtime). */
const IMPERIAL = 1;

/** Shows a stored value in the player's unit and turns typed text back into the stored unit. */
export interface Converter {
    unit: string;
    /** For the input field. Only the display is rounded, the stored value stays exact (60 mph = 96.56 km/h, shown as 97). */
    format: (stored: number) => string;
    /** Typed text to the stored unit for C#. Text that is no number goes through unchanged: C# reports it. */
    toStored: (text: string) => string;
}

/** @param perStored how many of the shown unit make one of the stored unit. */
const converter = (unit: string, perStored: number, decimals: number): Converter =>
    mapped(unit, (stored) => stored * perStored, (shown) => shown / perStored, decimals, perStored === 1);

/** A converter from a pair of functions; toShown must rise steadily, so every shown value has exactly one stored value. */
const mapped = (unit: string, toShown: (stored: number) => number, fromShown: (shown: number) => number,
    decimals: number, identity = false): Converter => ({
    unit,
    format: (stored) => Number(toShown(stored).toFixed(decimals)).toString(),
    toStored: (text) => {
        const typed = text.trim();
        const value = Number(typed.replace(",", "."));
        return identity || typed === "" || !isFinite(value) ? typed : fromShown(value).toFixed(4);
    },
});

/**
 * Points of the game's North American speed signs: shown mph, km/h the vehicles may drive. The game picks the sign whose
 * value is closest to the lane's speed (NA_Speedlimit30 = 80 km/h). The steps are not even, so a fixed factor would show
 * a small road as 25 mph while its sign says 30. Between the points AVO goes in a straight line; above 70 mph and below
 * 25 mph it uses the plain factor (2 km/h of the game per km/h on the sign) so the line keeps rising.
 */
const NA_SIGNS: [number, number][] = [[0, 0], [25, 60], [30, 80], [35, 100], [45, 120], [55, 160], [65, 200], [70, 240]];
const GAME_KMH_PER_SIGN_MPH = 2 * KM_PER_MILE;

const interpolate = (points: [number, number][], x: number, from: 0 | 1): number => {
    const to = from === 0 ? 1 : 0;
    const last = points[points.length - 1];
    if (x >= last[from]) {
        const slope = from === 0 ? GAME_KMH_PER_SIGN_MPH : 1 / GAME_KMH_PER_SIGN_MPH;
        return last[to] + (x - last[from]) * slope;
    }
    if (x <= 0) return x * (points[1][to] / points[1][from]);
    for (let i = 1; i < points.length; i++) {
        const a = points[i - 1];
        const b = points[i];
        if (x <= b[from]) return a[to] + (x - a[from]) * (b[to] - a[to]) / (b[from] - a[from]);
    }
    return last[to];
};

const KMH = converter("km/h", 1, 0);
const MPH = converter("mph", 1 / KM_PER_MILE, 0);
/** As on the EU signs: EU_Speedlimit40 = 80 km/h, for all of them. */
const KMH_SIGNS = converter("km/h", 0.5, 0);
/** European theme with mph: its signs show km/h, so half of the game's km/h, in mph (sign 40 km/h = 25 mph). */
const MPH_HALF = converter("mph", 0.5 / KM_PER_MILE, 0);
const MPH_SIGNS = mapped("mph", (kmh) => interpolate(NA_SIGNS, kmh, 1), (mph) => interpolate(NA_SIGNS, mph, 0), 0);
const METRES = converter("m/s²", 1, 2);
const FEET = converter("ft/s²", FEET_PER_METRE, 1);

/** Option "Match speeds to road signs" (Setting.SpeedsAsOnSigns). */
const speedsAsOnSigns$ = bindValue<boolean>("avo", "speedsAsOnSigns", true);
/** The city has the North American theme: mph signs with their own steps (NA_SIGNS). */
const northAmericanSigns$ = bindValue<boolean>("avo", "northAmericanSigns", false);

/**
 * Speeds and accelerations in the unit chosen in the game's options (Interface > Units), and speeds at the scale of the
 * speed signs if the option is on. Only the display and the input change: C#, VehicleData.xml and the savegame always
 * hold the game's km/h and m/s².
 */
export const useUnits = () => {
    const { unitSettings } = useLocalization();
    const imperial = Number(unitSettings?.unitSystem) === IMPERIAL;
    const signScale = useValue(speedsAsOnSigns$);
    const northAmerican = useValue(northAmericanSigns$);
    const atSigns = imperial ? (northAmerican ? MPH_SIGNS : MPH_HALF) : KMH_SIGNS;
    const atGame = imperial ? MPH : KMH;
    const speed = signScale ? atSigns : atGame;
    return {
        speed,
        /** For the examples of the "i": a game km/h as on the signs and as the game's value, whatever the option. */
        signLabel: (kmh: number) => `${atSigns.format(kmh)} ${atSigns.unit}`,
        gameLabel: (kmh: number) => `${atGame.format(kmh)} ${atGame.unit}`,
        /** Speeds are shown at the scale of the signs: the info button next to them explains it. */
        signScale,
        acceleration: imperial ? FEET : METRES,
        /** Whole number with unit, e.g. "87 mph". */
        speedLabel: (kmh: number) => `${speed.format(kmh)} ${speed.unit}`,
    };
};
