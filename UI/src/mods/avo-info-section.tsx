// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

import { trigger } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import { getModule } from "cs2/modding";
import { Button } from "cs2/ui";
import { useUnits } from "./units";
import styles from "./avo-window.module.scss";

/** Properties written by VehicleInfoSection.OnWriteProperties (C#). */
interface SectionProps {
    prefab: string;
    maxSpeed: number;
    changed: boolean;
    spawnOff: boolean;
}

// InfoSection and InfoRow are declared in the cs2/ui types, but the game does not export them there:
// take them from the game's module registry.
const PANEL = "game-ui/game/components/selected-info-panel/shared-components/";
const InfoSection: any = getModule(PANEL + "info-section/info-section.tsx", "InfoSection");
const InfoRow: any = getModule(PANEL + "info-row/info-row.tsx", "InfoRow");

const SECTION_TYPE = "AdvancedVehicleOptions.Systems.VehicleInfoSection";

const AvoInfoSection = (props: SectionProps) => {
    const { translate } = useLocalization();
    const units = useUnits();
    const t = (key: string, fallback: string) => translate(`AdvancedVehicleOptions.UI[${key}]`, fallback) ?? fallback;
    const t1 = (key: string, fallback: string, value: string) => t(key, fallback).replace("{0}", value);
    // Head row: whether AVO changed this vehicle. Second row: its max speed setting (not the current speed).
    const state = props.spawnOff
        ? t("INFO_SPAWN_OFF", "Spawning off")
        : props.changed
        ? t("INFO_CHANGED", "Changed by AVO")
        : t("INFO_DEFAULT", "Game values");
    return (
        <InfoSection disableFocus={true}>
            <InfoRow left="Advanced Vehicle Options" right={state} uppercase={true} disableFocus={true} />
            <InfoRow
                left={props.maxSpeed >= 0 ? t1("INFO_MAX_SPEED", "Max speed {0}", units.speedLabel(props.maxSpeed)) : ""}
                right={
                    <Button variant="flat" className={styles.infoButton} onSelect={() => trigger("avo", "openWith", props.prefab)}>
                        {t("INFO_OPEN", "Show in AVO")}
                    </Button>
                }
                subRow={true}
                disableFocus={true}
            />
        </InfoSection>
    );
};

/** Adds the AVO section to the game's list of info panel sections (key = C# type name of the section). */
export const extendInfoSections = (components: any) => {
    components[SECTION_TYPE] = (props: SectionProps) => <AvoInfoSection {...props} />;
    return components;
};
