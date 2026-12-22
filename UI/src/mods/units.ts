// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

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
const converter = (unit: string, perStored: number, decimals: number): Converter => ({
    unit,
    format: (stored) => Number((stored * perStored).toFixed(decimals)).toString(),
    toStored: (text) => {
        const typed = text.trim();
        const value = Number(typed.replace(",", "."));
        return perStored === 1 || typed === "" || !isFinite(value) ? typed : (value / perStored).toFixed(4);
    },
});

const KMH = converter("km/h", 1, 0);
const MPH = converter("mph", 1 / KM_PER_MILE, 0);
const METRES = converter("m/s²", 1, 2);
const FEET = converter("ft/s²", FEET_PER_METRE, 1);

/**
 * Speeds and accelerations in the unit chosen in the game's options (Interface > Units). Only the display and the
 * input change: C#, VehicleData.xml and the savegame always hold km/h and m/s².
 */
export const useUnits = () => {
    const { unitSettings } = useLocalization();
    const imperial = Number(unitSettings?.unitSystem) === IMPERIAL;
    const speed = imperial ? MPH : KMH;
    return {
        speed,
        acceleration: imperial ? FEET : METRES,
        /** Whole number with unit, e.g. "87 mph". */
        speedLabel: (kmh: number) => `${speed.format(kmh)} ${speed.unit}`,
    };
};
