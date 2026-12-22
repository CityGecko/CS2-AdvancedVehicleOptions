// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

import { ModRegistrar } from "cs2/modding";
import { AvoButtonTopLeft, AvoButtonUniversal, AvoWindow } from "mods/avo-window";
import { extendInfoSections } from "mods/avo-info-section";
import { VehicleControllerNotice } from "mods/vc-notice";

const register: ModRegistrar = (moduleRegistry) => {
    moduleRegistry.append("GameTopLeft", AvoButtonTopLeft);
    // The game shows its "Universal Mods" button as soon as any mod appends here (once, at load).
    moduleRegistry.append("UniversalModMenu", AvoButtonUniversal);
    moduleRegistry.append("Game", AvoWindow);
    // Compatibility warning (Vehicle Controller): in the main menu and in the city.
    moduleRegistry.append("Menu", VehicleControllerNotice);
    moduleRegistry.append("Game", VehicleControllerNotice);
    moduleRegistry.extend(
        "game-ui/game/components/selected-info-panel/selected-info-sections/selected-info-sections.tsx",
        "selectedInfoSectionComponents",
        extendInfoSections
    );
};

export default register;
