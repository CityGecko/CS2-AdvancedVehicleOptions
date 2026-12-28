// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

import { useEffect, useState } from "react";
import { bindValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import { Button, Tooltip } from "cs2/ui";
import { Converter, useUnits } from "./units";
import styles from "./avo-window.module.scss";
import passengerWagonIcon from "images/passenger-wagon.png";
import subwayWagonIcon from "images/subway-wagon.png";
import tramWagonIcon from "images/tram-wagon.png";

// Parts used by the window and its pages. This file must not import any of them: modules that import each other
// break at load time, and the game then shows no AVO at all.

export const GROUP = "avo";

/** true: the loaded city has its own values, saved with the city. */
export const cityValues$ = bindValue<boolean>(GROUP, "cityValues", false);

// Game icons per category (Media/Game/Icons).
const CATEGORY_ICONS: Record<string, string> = {
    PrivateCar: "Traffic",
    Bicycle: "Bicycle",
    Taxi: "Taxi",
    Bus: "Bus",
    Tram: "Tram",
    Subway: "Subway",
    PassengerTrain: "Train",
    PassengerShip: "Ship",
    Ferry: "Ship",
    PassengerPlane: "Airplane",
    PassengerHelicopter: "Airplane",
    Rocket: "TransportUnlocking",
    Police: "Police",
    FireRescue: "FireSafety",
    Healthcare: "Healthcare",
    Deathcare: "Deathcare",
    Garbage: "Garbage",
    Post: "PostService",
    Maintenance: "RoadMaintenanceDepot",
    PrisonerTransport: "Police",
    Evacuation: "Bus",
    Truck: "CargoTruck",
    CargoTrain: "CargoTrain",
    CargoShip: "CargoShip",
    CargoPlane: "CargoAirplane",
    Farming: "AgricultureCar",
    Forestry: "ForestryCar",
    Mining: "OreTruck",
    Oil: "Oil",
    Fishing: "FishingLine",
    OtherWork: "Workers",
    Other: "Transportation",
};

export const categoryIcon = (id: string) => `Media/Game/Icons/${CATEGORY_ICONS[id] ?? "Transportation"}.svg`;
/**
 * Own icons for vehicles whose game icon only repeats the one of their engine
 * (wagons drawn for AVO evo with Copilot, 18.12.2026).
 */
const OWN_ICONS: { [prefab: string]: string } = {
    EU_TrainPassengerCar01: passengerWagonIcon,
    NA_TrainPassengerCar01: passengerWagonIcon,
    SubwayCar01: subwayWagonIcon,
    TramCar01: tramWagonIcon,
};

/** Picture of a vehicle; the icon of its category if it has none or its picture cannot be loaded (e.g. an icon mod is missing). */
export const VehicleIcon = (props: { v: { icon: string; category: string; name: string }; className: string }) => {
    const { icon, category, name } = props.v;
    const [failed, setFailed] = useState("");
    const own = OWN_ICONS[name] || icon;
    return <img className={props.className} src={own && own !== failed ? own : categoryIcon(category)} onError={() => setFailed(own)} />;
};

export const FIELD_TEXT: Record<string, [string, string]> = {
    // Empty unit for speed, acceleration and braking: it follows the game options, see useUnits.
    MaxSpeed: ["Max speed", ""],
    Acceleration: ["Acceleration", ""],
    Braking: ["Braking", ""],
    TurningSlow: ["Turning (slow)", "°/s"],
    TurningFast: ["Turning (fast)", "°/s"],
    Capacity: ["Capacity", ""],
    Probability: ["Spawn probability", "%"],
    Springs: ["Springs", "%"],
    Dampers: ["Dampers", "%"],
    Lean: ["Lean in curves", "%"],
    Nod: ["Nod when braking", "%"],
    RoadWear: ["Road wear", "%"],
    Noise: ["Noise", "%"],
    AirPollution: ["Air pollution", "%"],
};

/**
 * What "Capacity" means, by category: kind of load (part of the text key), English label and unit.
 * Neutral units for all loads; the game shows the same numbers as kg or m³.
 */
type CapacityKind = "PEOPLE" | "PASSENGERS" | "PRISONERS" | "ARRESTED" | "CARGO" | "GARBAGE" | "MAIL" | "WATER" | "MAINTENANCE" | "WORK";

const CAPACITY_TEXT: Record<CapacityKind, [string, string]> = {
    PEOPLE: ["Capacity", "people"],
    PASSENGERS: ["Capacity", "passengers"],
    PRISONERS: ["Capacity", "prisoners"],
    ARRESTED: ["Arrested people", "criminals"],
    CARGO: ["Cargo capacity", "units"],
    GARBAGE: ["Garbage capacity", "units"],
    MAIL: ["Mail capacity", "units"],
    WATER: ["Water supply", "units"],
    MAINTENANCE: ["Work per trip", "work units"],
    WORK: ["Work per trip", "work units"],
};

const CAPACITY_KIND: Record<string, CapacityKind> = {
    PrivateCar: "PEOPLE",
    Bicycle: "PEOPLE",
    PrisonerTransport: "PRISONERS",
    Police: "ARRESTED",
    Truck: "CARGO",
    CargoTrain: "CARGO",
    CargoShip: "CARGO",
    CargoPlane: "CARGO",
    Garbage: "GARBAGE",
    Post: "MAIL",
    FireRescue: "WATER",
    Maintenance: "MAINTENANCE",
    Forestry: "WORK",
    Farming: "WORK",
    Mining: "WORK",
    Oil: "WORK",
    Fishing: "WORK",
    OtherWork: "WORK",
};

/** Side effects the player cannot see in the number itself, by text key of the field: shown as tooltip. */
export const FIELD_HINT: Record<string, string> = {
    FIELD_GARBAGE_CAPACITY:
        "Garbage facilities reserve free space for a full load of every truck on the road. With very large trucks, a small or nearly full facility sends out fewer of them.",
};

const textKey = (text: string) => text.toUpperCase().replace(/ /g, "_");

/** Text key, English text and unit of a field. */
export const fieldText = (key: string, category: string): { key: string; label: string; unitKey: string; unit: string } => {
    if (key === "Capacity") {
        const kind = CAPACITY_KIND[category] ?? "PASSENGERS";
        const [label, unit] = CAPACITY_TEXT[kind];
        // The same word has the same key: "Cargo capacity" = FIELD_CARGO_CAPACITY, "work units" = UNIT_WORK_UNITS.
        return { key: `FIELD_${textKey(label)}`, label, unitKey: `UNIT_${textKey(unit)}`, unit };
    }

    const [label, unit] = FIELD_TEXT[key] ?? [key, ""];
    return { key: `FIELD_${key.toUpperCase()}`, label, unitKey: "", unit };
};

/** Name of a good from the game itself, in the player's language. */
export const useGoodName = () => {
    const { translate } = useLocalization();
    return (good: string) => translate(`Resources.TITLE[${good}]`, good) ?? good;
};

/** Text from the mod's locale ("AdvancedVehicleOptions.UI[KEY]"); {0}, {1} ... are filled in. */
export const useText = () => {
    const { translate } = useLocalization();
    return (key: string, fallback: string, ...args: (string | number)[]) => {
        let text = translate(`AdvancedVehicleOptions.UI[${key}]`, fallback) ?? fallback;
        args.forEach((arg, i) => {
            text = text.split(`{${i}}`).join(String(arg));
        });
        return text;
    };
};

export const format = (value: number) => (Math.round(value * 100) / 100).toString();

/** Fields whose unit follows the game's options; null for all others. */
/**
 * Small "i" next to a speed: the game's speed signs show half the speed vehicles drive, and whether AVO shows the signs'
 * scale or the game's values (option "Match speeds to road signs").
 */
export const SpeedInfo = () => {
    const t = useText();
    const { signScale, signLabel, gameLabel } = useUnits();
    // Examples in the player's unit: a small road (80 km/h in the game, sign 40 km/h, 25 or 30 mph) and a truck (180).
    const road = [signLabel(80), gameLabel(80)];
    const text = signScale
        ? t("SPEED_INFO_SIGNS", "Speeds match the road signs: the speed signs of the game show half the speed vehicles really drive. AVO shows all speeds at the scale of the signs.\n\nExample: on a road signed {0}, cars drive up to {1} in the game. A truck shown with {2} drives up to {3}.\n\nOptions page: \"Match speeds to road signs\".", ...road, signLabel(180), gameLabel(180))
        : t("SPEED_INFO_GAME", "Speeds are the game's own values. The speed signs of the game show half of them.\n\nExample: on a road signed {0}, cars drive up to {1} in the game.\n\nTo see speeds as on the signs, tick \"Match speeds to road signs\" on the options page.", ...road);
    return (
        // React tooltips do not break at "\n": one line per <div>, an empty line as space.
        <Tooltip tooltip={<div>{text.split("\n").map((line, i) => <div key={i} style={line ? undefined : { height: "8rem" }}>{line}</div>)}</div>}>
            <div className={styles.speedInfo}>i</div>
        </Tooltip>
    );
};

export const converterFor = (units: ReturnType<typeof useUnits>, key: string): Converter | null =>
    key === "MaxSpeed" ? units.speed : key === "Acceleration" || key === "Braking" ? units.acceleration : null;

/** First click arms the button, the second within 4 s does it (no dialog needed). */
export const ConfirmButton = (props: { label: string; onConfirm: () => void; disabled?: boolean; className?: string }) => {
    const t = useText();
    const [armed, setArmed] = useState(false);
    useEffect(() => {
        if (!armed) {
            return;
        }

        const timer = setTimeout(() => setArmed(false), 4000);
        return () => clearTimeout(timer);
    }, [armed]);
    return (
        <Button
            variant="flat"
            disabled={props.disabled}
            className={`${armed ? styles.actionArmed : styles.action} ${props.className ?? ""} ${props.disabled ? styles.buttonDisabled : ""}`}
            onSelect={() => {
                if (armed) {
                    setArmed(false);
                    props.onConfirm();
                } else {
                    setArmed(true);
                }
            }}
        >
            {armed ? t("CONFIRM", "Click again") : props.label}
        </Button>
    );
};
