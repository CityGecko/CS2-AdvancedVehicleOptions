// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

import { useEffect, useRef, useState } from "react";
import { bindValue, trigger, useValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import { getModule } from "cs2/modding";
import { Button, FloatingButton, Panel, Scrollable, Tooltip } from "cs2/ui";
import buttonIcon from "images/avo-button.png";
import { categoryIcon, cityValues$, ConfirmButton, converterFor, FIELD_HINT, FIELD_TEXT, fieldText, format, GROUP, SpeedInfo, useGoodName, useText, VehicleIcon } from "./shared";
import { TransferPanel } from "./transfer-panel";
import { useUnits } from "./units";
import styles from "./avo-window.module.scss";

interface Category {
    id: string;
    localeId: string;
    english: string;
    count: number;
}

interface Vehicle {
    name: string;
    displayName: string;
    category: string;
    trailer: boolean;
    dlc: string;
    origin: string;
    /** false: no page on Paradox Mods. */
    hasModPage: boolean;
    icon: string;
    changed: boolean;
    spawnOff: boolean;
}

interface Field {
    key: string;
    group: string;
    value: number;
    vanilla: number;
    changed: boolean;
}

interface Details {
    name: string;
    displayName: string;
    category: string;
    dlc: string;
    origin: string;
    /** false: no page on Paradox Mods. */
    hasModPage: boolean;
    icon: string;
    pulledBy: string[];
    canSync: boolean;
    followsEngine: boolean;
    differs: string[];
    trailer: boolean;
    moving: number;
    parked: number;
    /** Of both: not visible, "show next" skips them. */
    hidden: number;
    changed: boolean;
    fields: Field[];
    spawn: boolean;
    sizeClass: string;
    sizeClassVanilla: string;
    sizeClassAllowed: boolean;
    goods: string[];
    goodsVanilla: string[];
    goodsChoice: string[];
    colors: Colors | null;
}

interface Colors {
    changed: boolean;
    /** AVO's colours also replace the line or company colour. */
    ownLineColor: boolean;
    /** Channels that are pure white in every set of the game: the model most likely does not use them. */
    whiteInGame: boolean[];
    /** Channels the game takes from the line or company colour. */
    external: boolean[];
    /** Colour sets, three "#RRGGBB" each. */
    sets: string[][];
}

interface RgbaColor {
    r: number;
    g: number;
    b: number;
    a: number;
}

/** The game's colour field with picker (not exported in cs2/ui). */
const ColorField: any = getModule("game-ui/common/input/color-picker/color-field/color-field.tsx", "ColorField");

const windowOpen$ = bindValue<boolean>(GROUP, "windowOpen", false);
const selected$ = bindValue<string>(GROUP, "selected", "");
const message$ = bindValue<string>(GROUP, "message", "");
const warnings$ = bindValue<string[]>(GROUP, "warnings", []);
const syncParts$ = bindValue<boolean>(GROUP, "syncParts", true);
const alphabetical$ = bindValue<boolean>(GROUP, "categoriesAlphabetical", false);
const categories$ = bindValue<Category[]>(GROUP, "categories", []);
const vehicles$ = bindValue<Vehicle[]>(GROUP, "vehicles", []);
const details$ = bindValue<Details | null>(GROUP, "details", null);

const ALL = "";

const GROUP_TEXT: Record<string, string> = {
    Driving: "Driving",
    Properties: "Properties",
    Suspension: "Suspension",
    Environment: "Environment",
};

const useCategoryName = () => {
    const { translate } = useLocalization();
    return (c: Category | undefined) => (c ? translate(c.localeId, c.english) ?? c.english : "");
};

/** 0 = top left, 1 = the game's "Universal Mods" menu (Setting.ButtonPlace). Both places are registered, one shows nothing. */
const buttonLocation$ = bindValue<number>(GROUP, "buttonLocation", 0);

/**
 * The top left slot is always mounted. While the button is in the "Universal Mods" menu it keeps an invisible copy of the
 * icon there, so the game has loaded it before the menu opens (else the icon appears late).
 */
export const AvoButtonTopLeft = () =>
    useValue(buttonLocation$) === 0 ? (
        <AvoButton />
    ) : (
        <img src={buttonIcon} style={{ position: "absolute", width: "1rem", height: "1rem", opacity: 0, pointerEvents: "none" }} />
    );
export const AvoButtonUniversal = () => (useValue(buttonLocation$) === 1 ? <AvoButton /> : null);

export const AvoButton = () => {
    const open = useValue(windowOpen$);
    return (
        <FloatingButton
            src={buttonIcon}
            tinted={false}
            selected={open}
            tooltipLabel="Advanced Vehicle Options evo"
            onSelect={() => trigger(GROUP, "toggleWindow")}
        />
    );
};

/** Key for the list, "count up|down|space" (see VehicleUISystem.Keys). */
const listKey$ = bindValue<string>(GROUP, "listKey", "");
const locatePos$ = bindValue<string>(GROUP, "locatePos", "");
const locateState$ = bindValue<string>(GROUP, "locateState", "");

/** Small window: only the vehicle, its counts and the pin (state in C#, the pin can switch to it). */
const windowSmall$ = bindValue<boolean>(GROUP, "windowSmall", false);

/** Where the big and the small window were last (fractions as the game's draggable panel uses them). */
const positions: { [key: string]: { x: number; y: number } } = {
    big: { x: 0.12, y: 0.1 },
    small: { x: 0.12, y: 0.1 },
};

/** Remembers the panel position when it closes or switches size (the game's panel does not report it). */
const useRememberPosition = (key: string, className: string) => {
    useEffect(() => {
        const read = () => {
            const el = document.querySelector("." + className.split(" ")[0]) as HTMLElement | null;
            if (!el) {
                return;
            }

            const r = el.getBoundingClientRect();
            const w = window.innerWidth - r.width;
            const h = window.innerHeight - r.height;
            const clamp = (v: number) => Math.min(1, Math.max(0, v));
            positions[key] = { x: w > 0 ? clamp(r.left / w) : 0, y: h > 0 ? clamp(r.top / h) : 0 };
        };
        // The panel does not report drags, and on close it is gone before a cleanup could read it. Every drag
        // and every click on "close" or "minimize" ends with a mouse-up while the panel is still there.
        document.addEventListener("mouseup", read, true);
        return () => document.removeEventListener("mouseup", read, true);
    }, []);
};

export const AvoWindow = () => {
    const open = useValue(windowOpen$);
    const collapsed = useValue(windowSmall$);
    const setCollapsed = (on: boolean) => trigger(GROUP, "setWindowSmall", on);
    if (!open) {
        return null;
    }

    return collapsed ? <SmallWindow onExpand={() => setCollapsed(false)} /> : <BigWindow onCollapse={() => setCollapsed(true)} />;
};

const dockInfoPanel$ = bindValue<boolean>(GROUP, "dockInfoPanel", true);

/** The game's info panel of the selected object (its CSS class carries a build hash, so match the start). */
const findInfoPanel = (): DOMRect | null => {
    let best: DOMRect | null = null;
    document.querySelectorAll('[class*="selected-info-panel_"]').forEach((el) => {
        const r = (el as HTMLElement).getBoundingClientRect();
        if (r.width > 100 && r.height > 50 && (!best || r.width * r.height > best.width * best.height)) {
            best = r;
        }
    });
    return best;
};

/** Gap between the info panel and the small window. */
const DOCK_GAP = 25;

/**
 * After a pin jump the game opens its info panel (option): move the window next to it, at the same height.
 * Returns a key for the panel: the game's draggable panel only reads its initial position.
 */
const useDockToInfoPanel = (key: string, className: string) => {
    const dock = useValue(dockInfoPanel$);
    const jump = useValue(locatePos$);
    const [placed, setPlaced] = useState(0);
    useEffect(() => {
        if (!dock || !jump) {
            return;
        }

        let tries = 0;
        const timer = setInterval(() => {
            const info = findInfoPanel();
            const own = document.querySelector("." + className.split(" ")[0]) as HTMLElement | null;
            if (info && own) {
                clearInterval(timer);
                const r = own.getBoundingClientRect();
                const w = window.innerWidth - r.width;
                const h = window.innerHeight - r.height;
                const clamp = (v: number) => Math.min(1, Math.max(0, v));
                const x = w > 0 ? clamp((info.right + DOCK_GAP) / w) : 0;
                const y = h > 0 ? clamp(info.top / h) : 0;
                if (Math.abs(x - positions[key].x) > 0.002 || Math.abs(y - positions[key].y) > 0.002) {
                    positions[key] = { x, y };
                    setPlaced((n) => n + 1);
                }
            } else if (++tries > 20) {
                clearInterval(timer);
            }
        }, 50);
        return () => clearInterval(timer);
    }, [jump, dock]);
    return placed;
};

const SmallWindow = (props: { onExpand: () => void }) => {
    useRememberPosition("small", styles.windowCompact);
    const placed = useDockToInfoPanel("small", styles.windowCompact);
    return (
        <Panel
            key={placed}
            draggable={true}
            initialPosition={positions.small}
            className={styles.windowCompact}
            header={<div className={styles.title}>Advanced Vehicle Options evo</div>}
            onClose={() => trigger(GROUP, "toggleWindow")}
        >
            <CompactBar onExpand={props.onExpand} />
        </Panel>
    );
};

/** Category and search of the list; the right column needs them for the "nothing found" hint. */
interface ListFilter {
    category: string;
    setCategory: (id: string) => void;
    search: string;
    setSearch: (text: string) => void;
}

/** Same rule as the list: display name or prefab name contains the search text. */
const matchesSearch = (v: Vehicle, query: string) =>
    !query || v.displayName.toLowerCase().includes(query) || v.name.toLowerCase().includes(query);

const BigWindow = (props: { onCollapse: () => void }) => {
    useRememberPosition("big", styles.window);
    const placed = useDockToInfoPanel("big", styles.window);
    const [category, setCategory] = useState(ALL);
    const [search, setSearch] = useState("");
    const [transfer, setTransfer] = useState(false);
    // What a "Click again" button on the "manage values" page asks, shown in the status.
    const [question, setQuestion] = useState("");
    const filter: ListFilter = { category, setCategory, search, setSearch };
    // Arrow keys and space belong to the list while the mouse is over it, otherwise to the game (camera, pause).
    const [hover, setHover] = useState(false);
    const keys = hover && !transfer;
    useEffect(() => {
        if (!keys) return;
        trigger(GROUP, "keysWanted", true);
        return () => trigger(GROUP, "keysWanted", false);
    }, [keys]);
    return (
        <Panel
            key={placed}
            draggable={true}
            initialPosition={positions.big}
            className={styles.window}
            header={<div className={styles.title}>Advanced Vehicle Options evo</div>}
            onClose={() => trigger(GROUP, "toggleWindow")}
        >
            <div className={styles.columns} onMouseEnter={() => setHover(true)} onMouseLeave={() => setHover(false)}>
                {transfer ? (
                    <TransferPanel onQuestion={setQuestion} />
                ) : (
                    <>
                        <VehicleList filter={filter} />
                        <OptionsPanel onCollapse={props.onCollapse} filter={filter} />
                    </>
                )}
            </div>
            <div className={styles.bottom}>
                <StorageRow transfer={transfer} question={transfer ? question : ""} onTransfer={() => {
                    trigger(GROUP, "clearError");
                    setTransfer(!transfer);
                }} />
            </div>
        </Panel>
    );
};

// ------------------------------------------------------------------ left: category, search, list

const VehicleList = (props: { filter: ListFilter }) => {
    const t = useText();
    const categoryName = useCategoryName();
    const alphabetical = useValue(alphabetical$);
    const rawCategories = useValue(categories$);
    const rawVehicles = useValue(vehicles$);
    // Categories come in AVO's order (as in AVO for Cities: Skylines). Option: alphabetical by the shown name;
    // "All vehicles" then lists the categories in the same order (stable sort keeps trailers under their engine).
    const categories = alphabetical
        ? [...rawCategories].sort((a, b) => categoryName(a).localeCompare(categoryName(b)))
        : rawCategories;
    const rank: { [id: string]: number } = {};
    categories.forEach((c, i) => (rank[c.id] = i));
    const vehicles = alphabetical
        ? rawVehicles
              .map((v, i) => ({ v, i }))
              .sort((a, b) => (rank[a.v.category] ?? 999) - (rank[b.v.category] ?? 999) || a.i - b.i)
              .map((x) => x.v)
        : rawVehicles;
    const selected = useValue(selected$);
    const { category, setCategory, search, setSearch } = props.filter;
    const [dropdown, setDropdown] = useState(false);

    // Follow the selection (e.g. a vehicle opened from its info panel) into its category.
    useEffect(() => {
        const v = vehicles.find((x) => x.name === selected);
        if (v && category !== ALL && v.category !== category) {
            setCategory(v.category);
        }
    }, [selected]);

    const query = search.trim().toLowerCase();
    const matches = (v: Vehicle, id: string) =>
        (id === ALL || v.category === id) && matchesSearch(v, query);
    // After a category change the selection must be a vehicle the list shows (category and search);
    // if the list is empty, nothing is selected.
    const chooseCategory = (id: string) => {
        setCategory(id);
        setDropdown(false);
        trigger(GROUP, "clearError");
        // "All vehicles" always starts at the top of the list (Karl 16.12.).
        const current = vehicles.find((v) => v.name === selected);
        if (id !== ALL && current && matches(current, id)) {
            return;
        }

        const first = vehicles.find((v) => matches(v, id));
        trigger(GROUP, "select", first ? first.name : "");
    };
    const shown = vehicles.filter((v) => matches(v, category));

    // Nothing selected yet (window opened for the first time): take the first vehicle of the list.
    useEffect(() => {
        if (!selected && !query && shown.length > 0) {
            trigger(GROUP, "select", shown[0].name);
        }
    }, [selected, vehicles.length]);
    const current = categories.find((c) => c.id === category);

    // Keys (see VehicleUISystem.Keys): arrows walk through the list, space switches the spawning of the selected vehicle.
    const searchInput = useRef<HTMLInputElement>(null);
    const listKey = useValue(listKey$);
    const lastKey = useRef(listKey);
    useEffect(() => {
        if (listKey === lastKey.current) return;
        lastKey.current = listKey;
        const key = listKey.split(" ")[1];
        const focus = document.activeElement as HTMLElement | null;
        const typing = focus?.tagName === "INPUT" || focus?.tagName === "TEXTAREA";
        // In a text field the keys are for the text; only the arrows work from the search field too.
        if (dropdown || (typing && (key === "space" || focus !== searchInput.current))) return;
        const at = shown.findIndex((v) => v.name === selected);
        if (key === "space") {
            // A button clicked before must not take the space as another click.
            focus?.blur?.();
            const v = shown[at];
            // Trailers spawn with their engine: only switching back on is possible, as with the checkbox.
            if (v && (!v.trailer || v.spawnOff)) trigger(GROUP, "setField", v.name, "Spawn", String(v.spawnOff));
            return;
        }

        const next = at < 0 ? shown[0] : shown[at + (key === "up" ? -1 : 1)];
        if (next) trigger(GROUP, "select", next.name);
    }, [listKey]);

    return (
        <div className={styles.left}>
            <div className={styles.dropdown}>
                <Button variant="flat" className={styles.dropdownToggle} onSelect={() => setDropdown(!dropdown)}>
                    {current ? <img className={styles.categoryIcon} src={categoryIcon(current.id)} /> : null}
                    <span className={styles.grow}>{current ? categoryName(current) : t("ALL", "All vehicles")}</span>
                    <img className={styles.arrow} src="Media/Glyphs/ThickStrokeArrowDown.svg" />
                </Button>
                {!dropdown ? null : (
                    <Scrollable className={styles.dropdownList} vertical={true} trackVisibility="scrollable">
                        <div
                            className={category === ALL ? styles.dropdownItemSelected : styles.dropdownItem}
                            onClick={() => chooseCategory(ALL)}
                        >
                            <span className={styles.grow}>{t("ALL", "All vehicles")}</span>
                            <span className={styles.count}>{vehicles.length}</span>
                        </div>
                        {categories.map((c) => (
                            <div
                                key={c.id}
                                className={c.id === category ? styles.dropdownItemSelected : styles.dropdownItem}
                                onClick={() => chooseCategory(c.id)}
                            >
                                <img className={styles.categoryIcon} src={categoryIcon(c.id)} />
                                <span className={styles.grow}>{categoryName(c)}</span>
                                <span className={styles.count}>{c.count}</span>
                            </div>
                        ))}
                    </Scrollable>
                )}
            </div>
            <div className={styles.searchBox}>
                <input
                    ref={searchInput}
                    className={styles.search}
                    type="text"
                    value={search}
                    onChange={(e) => setSearch(e.target.value)}
                    onKeyDown={(e) => {
                        // Delete empties the whole field.
                        if (e.keyCode === 46) {
                            e.preventDefault();
                            setSearch("");
                        }
                    }}
                />
                {search ? (
                    <div
                        className={styles.searchClear}
                        style={{ maskImage: "url(Media/Glyphs/Close.svg)" }}
                        onClick={() => setSearch("")}
                    />
                ) : (
                    <div className={styles.searchHint}>{t("SEARCH", "Search name ...")}</div>
                )}
            </div>
            <Scrollable className={styles.list} vertical={true} trackVisibility="reserve">
                <ScrollToSelected selected={selected} />
                {shown.length === 0 ? <div className={styles.noResult}>{t("NO_VEHICLE", "No vehicle found.")}</div> : null}
                {shown.map((v) => (
                    <div
                        key={v.name}
                        data-avo-vehicle={v.name}
                        className={[
                            v.name === selected ? styles.itemSelected : styles.item,
                            v.trailer && !query ? styles.trailer : "",
                            v.spawnOff ? styles.spawnOff : "",
                        ].join(" ")}
                        onClick={() => trigger(GROUP, "select", v.name)}
                    >
                        {v.trailer && !query ? <div className={styles.branch} /> : null}
                        <VehicleIcon className={styles.itemIcon} v={v} />
                        <div className={styles.grow}>
                            <div className={styles.itemName}>{v.displayName}</div>
                            <SubLine parts={[v.name, v.dlc]} v={v} />
                        </div>
                        {v.changed ? <div className={styles.changedDot} /> : null}
                    </div>
                ))}
            </Scrollable>
            {category === ALL ? <AllActions /> : <CategoryActions category={category} />}
        </div>
    );
};

/**
 * Scrolls the list so the selected vehicle is visible (e.g. after "Show in AVO" in the info panel).
 * Only moves the list if the vehicle is outside the visible part.
 */
const ScrollToSelected = (props: { selected: string }) => {
    const marker = useRef<HTMLDivElement>(null);
    useEffect(() => {
        const timer = setTimeout(() => {
            const list = marker.current?.parentElement;
            if (!list || !props.selected) return;
            let item: HTMLElement | null = null;
            for (let i = 0; i < list.children.length; i++) {
                const child = list.children[i] as HTMLElement;
                if (child.getAttribute("data-avo-vehicle") === props.selected) {
                    item = child;
                    break;
                }
            }
            if (!item) return;
            let box: HTMLElement | null = list;
            while (box && box.scrollHeight <= box.clientHeight + 1) box = box.parentElement;
            if (!box) return;
            const b = box.getBoundingClientRect();
            const r = item.getBoundingClientRect();
            if (r.top < b.top || r.bottom > b.bottom) {
                box.scrollTop += r.top - b.top - (b.height - r.height) / 2;
            }
        }, 50);
        return () => clearTimeout(timer);
    }, [props.selected]);
    return <div ref={marker} style={{ display: "none" }} />;
};

/** Below the list of all vehicles: only the reset (removing every vehicle of a city at once would be too much). */
const AllActions = () => {
    const t = useText();
    const changed = useValue(vehicles$).some((v) => v.changed);
    return (
        <div className={styles.categoryActions}>
            <div className={styles.counts}>{t("ALL", "All vehicles")}</div>
            <div className={styles.buttonRow}>
                <ConfirmButton label={t("RESET_ALL", "Default values for all vehicles")} disabled={!changed} onConfirm={() => trigger(GROUP, "resetAll")} />
            </div>
        </div>
    );
};

const CategoryActions = (props: { category: string }) => {
    const t = useText();
    return (
        <div className={styles.categoryActions}>
            {/* Same order as the buttons of the vehicle on the right; the line above says they act on the whole category. */}
            <div className={styles.counts}>{t("WHOLE_CATEGORY", "Whole category")}</div>
            <div className={styles.buttonRow}>
                <ConfirmButton label={t("REMOVE_DRIVING", "Remove driving")} onConfirm={() => trigger(GROUP, "removeCategory", props.category, false)} />
                <ConfirmButton label={t("REMOVE_PARKED", "Remove parked")} onConfirm={() => trigger(GROUP, "removeCategory", props.category, true)} />
                <ConfirmButton label={t("RESET_VEHICLE", "Default values")} onConfirm={() => trigger(GROUP, "resetCategory", props.category)} />
            </div>
        </div>
    );
};

// ------------------------------------------------------------------ right: values of the selected vehicle

/** Position of the last pin jump for this vehicle, e.g. "3 of 65" (empty before the first jump). */
const useLocatePos = (name: string) => {
    const t = useText();
    const [prefab, pos, count] = useValue(locatePos$).split(" ");
    return prefab === name && pos ? t("LOCATE_POS", "{0} of {1}", pos, count) : "";
};

/** Pin button: jumps to the next vehicle of this type in the city. */
const LocateButton = (props: { d: Details }) => {
    const t = useText();
    const d = props.d;
    const none = d.moving + d.parked - d.hidden <= 0;
    return (
        <Button
            variant="flat"
            className={`${styles.locate} ${none ? styles.buttonDisabled : ""}`}
            disabled={none}
            onSelect={() => trigger(GROUP, "locate", d.name)}
        >
            <img className={styles.locateIcon} src="Media/Editor/Locate.svg" />
            {t("LOCATE", "Show next in the city")}
        </Button>
    );
};

/** What the shown vehicle is doing (keys from VehicleUISystem.VehicleStatus). */
const STATUS_TEXT: { [key: string]: string } = {
    EMERGENCY: "Emergency run",
    BOARDING: "Boarding",
    DISEMBARKING: "Passengers leaving",
    EVACUATING: "Evacuating",
    REFUELING: "Refuelling",
    RETURNING: "Returning to depot",
    OUT_OF_SERVICE: "Out of service",
    ON_ROUTE: "On its line",
    OUTSIDE: "Outside connection",
    IN_ACCIDENT: "Involved in an accident",
    LOADING: "Loading",
    PASSENGERS: "With passengers",
    DISPATCHED: "On the way to a call",
    PATIENT: "Transporting a patient",
    AT_TARGET: "At the scene",
    EXTINGUISHING: "Extinguishing",
    RESCUING: "Rescuing",
    ACCIDENT: "At an accident",
    PATROL: "On patrol",
    TRANSPORTING: "Transporting",
    UNLOADING: "Unloading",
    COLLECTING: "Collecting",
    DELIVERING: "Delivering",
    CLEARING: "Clearing debris",
    WORKING: "Working",
    BUYING: "Picking up goods",
    LOADED: "Loaded",
    QUEUEING: "Waiting in a queue",
};

/** Name, "3 of 58", counts and the live state of the shown vehicle (small window and head of the main window). */
const VehicleInfo = (props: { d: Details }) => {
    const t = useText();
    const d = props.d;
    const units = useUnits();
    const pos = useLocatePos(d.name);
    const [statePrefab, state, kmh, status, limit] = useValue(locateState$).split(" ");
    // Speed limit of the lane (0 = none known, e.g. in the air); doubled on an emergency drive, as in the game.
    const limitText = Number(limit) > 0 ? t("STATE_LIMIT", ", allowed {0}", units.speedLabel(Number(limit))) : "";
    const motion =
        state === "driving"
            ? t("STATE_DRIVING", "Vehicle driving at {0}", units.speedLabel(Number(kmh))) + limitText
            : state === "parked"
            ? t("STATE_PARKED", "Vehicle parked")
            : t("STATE_STOPPED", "Vehicle stopped");
    const statusText = status && status !== "-" ? t("STATUS_" + status, STATUS_TEXT[status] ?? status) : "";
    const shown = statePrefab === d.name;
    const stateText = !shown ? "" : statusText ? `${motion}  ·  ${statusText}` : motion;
    return (
        <>
            <div className={styles.compactName}>
                <div className={styles.headerName}>{d.displayName}</div>
                {pos ? <div className={styles.compactPos}>{`·  ${pos}`}</div> : null}
            </div>
            <div className={styles.itemSub}>
                {t("IN_CITY", "In the city: {0} driving, {1} parked", d.moving, d.parked) +
                    (d.hidden > 0 ? " " + t("IN_CITY_HIDDEN", "({0} not visible: garage, depot)", d.hidden) : "")}
            </div>
            {/* Always one line, so the window does not change its height when a vehicle is shown. */}
            <div className={styles.compactState}>{stateText || t("STATE_NONE", "No vehicle shown yet")}</div>
        </>
    );
};

/** true while the pin shows a vehicle of this type (for "Remove this vehicle"). */
const useShown = (name: string) => useValue(locateState$).split(" ")[0] === name;

/** Removes the vehicle the pin shows (inactive while none is shown). */
const RemoveShownButton = (props: { name: string }) => {
    const t = useText();
    const shown = useShown(props.name);
    return (
        <ConfirmButton
            className={styles.locate}
            label={t("REMOVE_SHOWN", "Remove this vehicle")}
            disabled={!shown}
            onConfirm={() => trigger(GROUP, "removeShown")}
        />
    );
};

/** Small line under a vehicle's name; for vehicles from mods it ends with where they come from, linked to the mod's page. */
const SubLine = (props: { parts: string[]; v: { name: string; origin: string; hasModPage: boolean } }) => {
    const { name, origin, hasModPage } = props.v;
    const text = props.parts.filter((x) => x).join("  ·  ");
    if (origin !== "ParadoxMods" && origin !== "Local") {
        return <div className={styles.itemSub}>{text}</div>;
    }

    return (
        <div className={styles.subLine}>
            <div className={styles.itemSub}>{text}</div>
            <div className={styles.subDot}>·</div>
            {hasModPage ? (
                <div
                    className={styles.modLink}
                    onClick={(e) => {
                        // Not also a click on the list entry.
                        e.stopPropagation();
                        trigger(GROUP, "openModPage", name);
                    }}
                >
                    {origin}
                </div>
            ) : (
                <div className={styles.itemSub}>{origin}</div>
            )}
        </div>
    );
};

/**
 * Head of both windows, the same markup in each: icon, vehicle info, prefab line and the three buttons.
 * Only the last button differs (minimize or restore).
 */
const VehicleHead = (props: { d: Details; windowLabel: string; onWindow: () => void }) => {
    const t = useText();
    const categoryName = useCategoryName();
    const categories = useValue(categories$);
    const d = props.d;
    return (
        <div className={styles.header}>
            <VehicleIcon className={styles.headerIcon} v={d} />
            <div className={styles.grow}>
                <VehicleInfo d={d} />
                <SubLine parts={[d.name, categoryName(categories.find((c) => c.id === d.category)), d.dlc]} v={d} />
                {d.pulledBy.length > 0 ? <div className={styles.itemSub}>{t("PULLED_BY", "Pulled by: {0}", d.pulledBy.join(", "))}</div> : null}
            </div>
            <div className={styles.headerButtons}>
                <LocateButton d={d} />
                <RemoveShownButton name={d.name} />
                <Button variant="flat" className={styles.locate} onSelect={props.onWindow}>
                    {props.windowLabel}
                </Button>
            </div>
        </div>
    );
};

const CompactBar = (props: { onExpand: () => void }) => {
    const t = useText();
    const d = useValue(details$);
    return (
        <div className={styles.compact}>
            {d ? (
                <VehicleHead d={d} windowLabel={t("RESTORE_WINDOW", "Restore main window")} onWindow={props.onExpand} />
            ) : (
                <div className={styles.compactEmpty}>
                    <div className={styles.itemSub}>{t("SELECT_VEHICLE", "Select a vehicle in the list.")}</div>
                    <Button variant="flat" className={styles.locate} onSelect={props.onExpand}>
                        {t("RESTORE_WINDOW", "Restore main window")}
                    </Button>
                </div>
            )}
        </div>
    );
};

/**
 * The search finds nothing in the chosen category (as in AVO for Cities: Skylines): say so, offer to clear the
 * search and, if other categories have matches, a link that switches to "All vehicles" and keeps the search.
 */
const NoMatchPanel = (props: { filter: ListFilter }) => {
    const t = useText();
    const vehicles = useValue(vehicles$);
    const f = props.filter;
    const query = f.search.trim().toLowerCase();
    const others = f.category === ALL ? 0 : vehicles.filter((v) => matchesSearch(v, query)).length;
    const showAll = () => {
        f.setCategory(ALL);
        const first = vehicles.find((v) => matchesSearch(v, query));
        trigger(GROUP, "select", first ? first.name : "");
    };
    return (
        <div className={styles.right}>
            <div className={styles.noMatch}>
                <div className={styles.noMatchTitle}>{t("NO_MATCH_TITLE", "No vehicle found for '{0}'", f.search.trim())}</div>
                <div className={styles.itemSub}>{t("NO_MATCH_HINT", "Change the search text or choose another category.")}</div>
                <Button variant="flat" className={styles.noMatchButton} onSelect={() => f.setSearch("")}>
                    {t("CLEAR_SEARCH", "Clear search")}
                </Button>
                {others > 0 ? (
                    <div className={styles.noMatchLink} onClick={showAll}>
                        {t("SHOW_ALL_MATCHES", "Show {0} match(es) in all categories", others)}
                    </div>
                ) : null}
            </div>
        </div>
    );
};

const OptionsPanel = (props: { onCollapse: () => void; filter: ListFilter }) => {
    const t = useText();
    const categoryName = useCategoryName();
    const categories = useValue(categories$);
    const d = useValue(details$);
    const vehicles = useValue(vehicles$);
    const f = props.filter;
    const query = f.search.trim().toLowerCase();
    const listEmpty = !!query && !vehicles.some((v) => (f.category === ALL || v.category === f.category) && matchesSearch(v, query));
    if (listEmpty) {
        return <NoMatchPanel filter={f} />;
    }

    if (!d) {
        return (
            <div className={styles.right}>
                <div className={styles.empty}>{t("SELECT_VEHICLE", "Select a vehicle in the list.")}</div>
            </div>
        );
    }

    const groups = Array.from(new Set(d.fields.map((f) => f.group)));
    return (
        <div className={styles.right}>
            <VehicleHead d={d} windowLabel={t("MINIMIZE_WINDOW", "Minimize main window")} onWindow={props.onCollapse} />
            <Scrollable className={styles.options} vertical={true} trackVisibility="reserve">
                <SpawnRow d={d} />
                {d.canSync ? <SyncRow engine={d.name} /> : null}
                <TrailerHint d={d} />
                {groups.map((g) => (
                    <div key={g} className={styles.group}>
                        <div className={styles.groupTitle}>{t("GROUP_" + g.toUpperCase(), GROUP_TEXT[g] ?? g)}</div>
                        {d.fields
                            .filter((f) => f.group === g)
                            .map((f) => (
                                <FieldRow key={f.key} vehicle={d.name} category={d.category} field={f} locked={d.followsEngine && (g === "Driving" || g === "Suspension")} />
                            ))}
                        {g === "Properties" ? <SizeClassRow d={d} /> : null}
                    </div>
                ))}
                <GoodsRow d={d} />
                <ColorsRow d={d} />
            </Scrollable>
            <div className={styles.footer}>
                <div className={styles.buttonRow}>
                    <ConfirmButton
                        label={t("REMOVE_DRIVING", "Remove driving")}
                        disabled={d.moving === 0}
                        onConfirm={() => trigger(GROUP, "remove", d.name, false)}
                    />
                    <ConfirmButton
                        label={t("REMOVE_PARKED", "Remove parked")}
                        disabled={d.parked === 0}
                        onConfirm={() => trigger(GROUP, "remove", d.name, true)}
                    />
                    <ConfirmButton
                        label={d.followsEngine ? t("RESET_TRAIN", "Default values (whole train)") : t("RESET_VEHICLE", "Default values")}
                        disabled={!d.changed && !d.followsEngine}
                        onConfirm={() => trigger(GROUP, "resetVehicle", d.name)}
                    />
                </div>
            </div>
        </div>
    );
};

const SpawnRow = (props: { d: Details }) => {
    const t = useText();
    const d = props.d;
    // Trailers and carriages spawn with their tractor or engine (as in AVO for CS1): no own switch,
    // unless an older entry switched one off - then it can be switched on again here.
    if (d.trailer && d.spawn) {
        return <div className={styles.hint}>{t("TRAILER_SPAWN", "Spawns with its tractor or engine.")}</div>;
    }

    return (
        <div className={styles.row}>
            <div
                className={d.spawn ? styles.checkboxChecked : styles.checkbox}
                onClick={() => trigger(GROUP, "setField", d.name, "Spawn", String(!d.spawn))}
            />
            <div className={styles.grow}>{t("ALLOW_SPAWN", "Allow this vehicle to spawn")}</div>
        </div>
    );
};

/** Engine of a train, tram, metro or bus with trailers: its driving and suspension values go to the trailers (as in AVO for CS1). */
const SyncRow = (props: { engine: string }) => {
    const t = useText();
    const sync = useValue(syncParts$);
    return (
        <div className={styles.row}>
            <div
                className={sync ? styles.checkboxChecked : styles.checkbox}
                onClick={() => trigger(GROUP, "setSyncParts", !sync, props.engine)}
            />
            <div className={styles.grow}>{t("SYNC_PARTS", "Synchronize trailers / carriages with this engine")}</div>
        </div>
    );
};

/** Trailer whose values follow the engine (locked). Values that differ from the engine: see Warnings. */
const TrailerHint = (props: { d: Details }) => {
    const t = useText();
    const d = props.d;
    if (d.followsEngine) {
        return <div className={styles.hint}>{t("FOLLOWS_ENGINE", "Driving and suspension values follow the engine. Switch off the synchronization at the engine to set them here.")}</div>;
    }

    return null;
};

const FieldRow = (props: { vehicle: string; category: string; field: Field; locked?: boolean }) => {
    const t = useText();
    const f = props.field;
    const converter = converterFor(useUnits(), f.key);
    const field = fieldText(f.key, props.category);
    const unit = converter ? converter.unit : field.unitKey ? t(field.unitKey, field.unit) : field.unit;
    const show = converter ? converter.format : format;
    const [text, setText] = useState(show(f.value));
    // New value from the game (after apply, another vehicle, another unit or the option "Match speeds to road signs"): show it.
    useEffect(() => setText(show(f.value)), [props.vehicle, f.value, unit, converter]);
    const commit = () => {
        const typed = text.trim();
        if (typed === show(f.value)) {
            return;
        }

        // The shown default is rounded: typing it means the exact default, not a changed value.
        const value = converter ? (typed === show(f.vanilla) ? "" : converter.toStored(typed)) : typed;
        trigger(GROUP, "setField", props.vehicle, f.key, value);
    };

    const hint = FIELD_HINT[field.key];
    const row = (
        <div className={f.changed ? `${styles.row} ${styles.rowChanged}` : styles.row}>
            <div className={styles.fieldLabel}>{t(field.key, field.label)}</div>
            {props.locked ? (
                // Locked (follows the engine): plain text, the game's own grey for disabled inputs is too faint.
                <div className={`${styles.number} ${styles.numberLocked}`}>{text}</div>
            ) : (
                <input
                    className={styles.number}
                    type="text"
                    value={text}
                    onChange={(e) => setText(e.target.value)}
                    onBlur={commit}
                    onKeyDown={(e) => {
                        if (e.key === "Enter") {
                            // Leaving the field commits the value (onBlur).
                            (e.target as HTMLInputElement).blur();
                        }
                    }}
                />
            )}
            <div className={styles.unit}>
                {unit}
                {f.key === "MaxSpeed" ? <SpeedInfo /> : null}
            </div>
            <div
                className={f.changed ? styles.defaultValueLink : styles.defaultValue}
                onClick={() => f.changed && !props.locked && trigger(GROUP, "setField", props.vehicle, f.key, "")}
            >
                {t("DEFAULT", "default {0}", show(f.vanilla))}
            </div>
        </div>
    );
    return hint ? <Tooltip tooltip={t(field.key + "_HINT", hint)}>{row}</Tooltip> : row;
};

const SizeClassRow = (props: { d: Details }) => {
    const t = useText();
    const d = props.d;
    if (!d.sizeClass) {
        return null;
    }

    return (
        <div className={d.sizeClass !== d.sizeClassVanilla ? `${styles.row} ${styles.rowChanged}` : styles.row}>
            <div className={styles.fieldLabel}>{t("FIELD_SIZECLASS", "Size class")}</div>
            <div className={styles.choices}>
                {["Small", "Medium", "Large"].map((s) => (
                    <Button
                        key={s}
                        variant="flat"
                        disabled={!d.sizeClassAllowed}
                        selected={d.sizeClass === s}
                        className={`${d.sizeClass === s ? styles.choiceSelected : styles.choice} ${d.sizeClassAllowed ? "" : styles.buttonDisabled}`}
                        onSelect={() => trigger(GROUP, "setField", d.name, "SizeClass", s)}
                    >
                        {t("SIZE_" + s.toUpperCase(), s)}
                    </Button>
                ))}
            </div>
            <div className={styles.defaultValue}>
                {d.sizeClassAllowed ? t("DEFAULT", "default {0}", t("SIZE_" + d.sizeClassVanilla.toUpperCase(), d.sizeClassVanilla)) : t("SIZE_FIXED", "fixed (depot)")}
            </div>
        </div>
    );
};

const GoodsRow = (props: { d: Details }) => {
    const t = useText();
    const goodName = useGoodName();
    const d = props.d;
    if (d.goodsChoice.length === 0) {
        return null;
    }

    const toggle = (good: string) => {
        const next = d.goods.includes(good) ? d.goods.filter((g) => g !== good) : [...d.goods, good];
        if (next.length > 0) {
            trigger(GROUP, "setField", d.name, "Goods", next.join(", "));
        }
    };
    return (
        <div className={styles.group}>
            <div className={styles.groupTitle}>{t("GROUP_GOODS", "Goods")}</div>
            <div className={styles.goods}>
                {d.goodsChoice.map((g) => (
                    <div
                        key={g}
                        className={[
                            d.goods.includes(g) ? styles.goodOn : styles.good,
                            d.goods.includes(g) !== d.goodsVanilla.includes(g) ? styles.goodChanged : "",
                        ].join(" ")}
                        onClick={() => toggle(g)}
                    >
                        {goodName(g)}
                    </div>
                ))}
            </div>
        </div>
    );
};

// ------------------------------------------------------------------ colours

const toRgba = (hex: string): RgbaColor => {
    const v = parseInt(hex.replace("#", ""), 16);
    return { r: ((v >> 16) & 255) / 255, g: ((v >> 8) & 255) / 255, b: (v & 255) / 255, a: 1 };
};

const toHex = (c: RgbaColor): string => {
    const h = (x: number) => Math.round(Math.max(0, Math.min(1, x)) * 255).toString(16).padStart(2, "0");
    return ("#" + h(c.r) + h(c.g) + h(c.b)).toUpperCase();
};

/**
 * Colour sets of the vehicle: every vehicle in the city picks one at random (private cars have many, services one).
 * A click on a set opens its three colours; channels from the line or company colour are left to the game.
 */
const ColorsRow = (props: { d: Details }) => {
    const t = useText();
    const d = props.d;
    const c = d.colors;
    const [open, setOpen] = useState(-1);
    useEffect(() => setOpen(-1), [d.name]);
    if (!c || c.sets.length === 0) {
        return null;
    }

    const shown = c.sets.length === 1 ? 0 : open;
    const edit = (action: string, set: number, channel = 0, hex = "") =>
        trigger(GROUP, "editColors", d.name, action, `${set} ${channel} ${hex}`.trim());
    const externalNames = [0, 1, 2].filter((i) => c.external[i]).map((i) => String(i + 1));
    // Line or company colours are white in the game too, but they are used: no hint for them (unless overridden).
    const whiteNames = [0, 1, 2]
        .filter((i) => c.whiteInGame[i] && (!c.external[i] || c.ownLineColor))
        .map((i) => String(i + 1));
    return (
        <div className={styles.group}>
            <div className={styles.groupTitle}>
                {t("GROUP_COLORS", "Colours")}
                {c.sets.length > 1 ? `  (${t("COLOR_SETS", "{0} sets, every vehicle picks one", c.sets.length)})` : ""}
            </div>
            {externalNames.length > 0 ? (
                <>
                    <div className={styles.row}>
                        <div
                            className={c.ownLineColor ? styles.checkboxChecked : styles.checkbox}
                            onClick={() => edit("ownLine", c.ownLineColor ? 0 : 1)}
                        />
                        <div className={styles.grow}>
                            {t("COLOR_OWN_LINE", "Own colour instead of the line or company colour (colour {0})", externalNames.join(", "))}
                        </div>
                    </div>
                    {c.ownLineColor ? null : (
                        <div className={styles.hint}>
                            {t("COLOR_EXTERNAL", "Colour {0}: replaced by the line or company colour while the vehicle serves a line or company of the city. Vehicles without one (e.g. regional buses from outside) show it.", externalNames.join(", "))}
                        </div>
                    )}
                </>
            ) : null}
            {whiteNames.length > 0 ? (
                <div className={styles.hint}>
                    {t("COLOR_WHITE", "Colour {0}: white in the game - this model probably does not use it, a change may show no effect.", whiteNames.join(", "))}
                </div>
            ) : null}
            <div className={c.changed ? `${styles.colorList} ${styles.rowChanged}` : styles.colorList}>
                {c.sets.map((set, i) => (
                    <div key={i}>
                        <div className={i === shown ? styles.colorSetOpen : styles.colorSet} onClick={() => setOpen(i === open ? -1 : i)}>
                            <div className={styles.colorSetLabel}>{t("COLOR_SET", "Set {0}", i + 1)}</div>
                            {set.map((hex, ch) => (
                                <div
                                    key={ch}
                                    className={c.external[ch] && !c.ownLineColor ? `${styles.swatch} ${styles.swatchExternal}` : styles.swatch}
                                    style={{ backgroundColor: hex }}
                                />
                            ))}
                        </div>
                        {i === shown ? (
                            <div className={styles.colorEdit}>
                                {set.map((hex, ch) => (
                                    <ColorChannel
                                        key={`${d.name}-${i}-${ch}`}
                                        label={t("COLOR_CHANNEL", "Colour {0}", ch + 1)}
                                        hex={hex}
                                        external={c.external[ch] && !c.ownLineColor}
                                        onPreview={(value) => edit("preview", i, ch, value)}
                                        onCommit={(value) => edit("set", i, ch, value)}
                                    />
                                ))}
                                <div className={styles.colorButtons}>
                                    <Button variant="flat" className={styles.action} onSelect={() => edit("add", i)}>
                                        {t("COLOR_COPY", "Copy set")}
                                    </Button>
                                    <Button
                                        variant="flat"
                                        className={`${styles.action} ${c.sets.length <= 1 ? styles.buttonDisabled : ""}`}
                                        disabled={c.sets.length <= 1}
                                        onSelect={() => {
                                            setOpen(-1);
                                            edit("remove", i);
                                        }}
                                    >
                                        {t("COLOR_REMOVE", "Remove set")}
                                    </Button>
                                </div>
                            </div>
                        ) : null}
                    </div>
                ))}
            </div>
            {c.changed || c.ownLineColor ? (
                <div className={styles.colorButtons}>
                    <ConfirmButton label={t("COLOR_RESET", "Game colours")} onConfirm={() => edit("reset", 0)} />
                </div>
            ) : null}
        </div>
    );
};

/** One colour with the game's picker; the colour is stored when the picker closes (not on every move). */
const ColorChannel = (props: {
    label: string;
    hex: string;
    external: boolean;
    onPreview: (hex: string) => void;
    onCommit: (hex: string) => void;
}) => {
    const [value, setValue] = useState<RgbaColor>(toRgba(props.hex));
    const latest = useRef(props.hex);
    // Live preview in the city, at most every 100 ms while the picker moves.
    const sent = useRef(props.hex);
    useEffect(() => {
        const timer = setInterval(() => {
            if (latest.current !== sent.current) {
                sent.current = latest.current;
                props.onPreview(latest.current);
            }
        }, 100);
        return () => clearInterval(timer);
    }, []);
    useEffect(() => {
        setValue(toRgba(props.hex));
        latest.current = props.hex;
        sent.current = props.hex;
    }, [props.hex]);
    const commit = () => {
        if (latest.current.toUpperCase() !== props.hex.toUpperCase()) {
            props.onCommit(latest.current);
        }
    };

    return (
        <div className={styles.row}>
            <div className={styles.fieldLabel}>{props.label}</div>
            {ColorField ? (
                <ColorField
                    className={styles.colorField}
                    value={value}
                    alpha={false}
                    hexInput={true}
                    colorWheel={false}
                    popupDirection="down"
                    onChange={(c: RgbaColor) => {
                        setValue(c);
                        latest.current = toHex(c);
                    }}
                    onClosePicker={commit}
                />
            ) : (
                <div className={styles.swatch} style={{ backgroundColor: props.hex }} />
            )}
            <div className={styles.colorHex}>{props.external ? `${props.hex} *` : props.hex}</div>
        </div>
    );
};

const KIND_NAMES: { [kind: string]: string } = {
    Road: "road vehicle",
    Helicopter: "helicopter",
    Airplane: "plane",
    Ship: "ship",
    Rail: "rail vehicle",
    Intelligence: "intelligence vehicle",
    RoadService: "road maintenance vehicle",
    Park: "park maintenance vehicle",
};

/** Warnings as in AVO for Cities: Skylines: a category that can no longer spawn, goods no truck carries. */
const Warnings = (props: { transfer: boolean }) => {
    const t = useText();
    const goodName = useGoodName();
    const categoryName = useCategoryName();
    const categories = useValue(categories$);
    const warnings = useValue(warnings$);
    const d = useValue(details$);
    const texts = warnings.map((w) => {
        const [key, arg] = [w.substring(0, w.indexOf(":")), w.substring(w.indexOf(":") + 1)];
        const [cat, kind] = arg.split(":");
        const catText = categoryName(categories.find((c) => c.id === cat)) || cat;
        const text =
            key === "NO_SPAWN" && kind
                ? t("WARN_NO_SPAWN_KIND", "{0}: no {1} can spawn - buildings that need one get no vehicle.",
                      catText, t("KIND_" + kind.toUpperCase(), KIND_NAMES[kind] ?? kind))
                : key === "NO_SPAWN"
                ? t("WARN_NO_SPAWN", "{0}: no vehicle of this category can spawn - this service gets no vehicles.", catText)
                : t("WARN_GOODS", "No truck carries these goods any more, companies will not get them by road: {0}", arg.split(", ").map(goodName).join(", "));
        return text;
    });
    if (d && !props.transfer && !d.followsEngine && d.differs.length > 0) {
        const names = d.differs.map((k) => t("FIELD_" + k.toUpperCase(), (FIELD_TEXT[k] ?? [k])[0])).join(", ");
        // First: it is about the vehicle the player is looking at.
        texts.unshift(t("DIFFERS_FROM_ENGINE", "{0} differs from its engine: {1}", d.displayName, names));
    }

    // Seconds since the first warning was shown.
    const [seconds, setSeconds] = useState(0);
    const count = texts.length;
    useEffect(() => {
        setSeconds(0);
        if (count < 2) {
            return;
        }

        const timer = setInterval(() => setSeconds((n) => n + 1), 1000);
        return () => clearInterval(timer);
    }, [count]);
    if (count === 0) {
        return <div className={styles.status} />;
    }

    if (count === 1) {
        return <StatusAlert text={texts[0]} />;
    }

    const shown = Math.floor(seconds / WARNING_SECONDS) % count;
    const left = WARNING_SECONDS - (seconds % WARNING_SECONDS);
    return <StatusAlert text={texts[shown]} note={t("WARN_NEXT", "({0}/{1}, next in {2} s)", shown + 1, count, left)} />;
};

/** Yellow on red; a text longer than two lines is complete in the tooltip. The note behind it is never cut off. */
const StatusAlert = (props: { text: string; note?: string }) => (
    <div className={styles.status}>
        <Tooltip tooltip={props.text}>
            <div className={styles.statusError}>
                <div className={styles.statusText}>{props.text}</div>
                {props.note ? <div className={styles.statusNote}>{props.note}</div> : null}
            </div>
        </Tooltip>
    </div>
);

/** Bottom row with a fixed height: status on the left, then for which cities the changes are, then the page button. */
const StorageRow = (props: { transfer: boolean; question: string; onTransfer: () => void }) => {
    const t = useText();
    const city = useValue(cityValues$);
    return (
        <div className={styles.storage}>
            <StatusLine transfer={props.transfer} question={props.question} />
            <div className={styles.storageText}>
                {city ? t("VALUES_FOR_CITY", "Your changes are for this city only") : t("VALUES_FOR_ALL", "Your changes are for all cities")}
            </div>
            <Button
                variant="flat"
                className={props.transfer ? `${styles.pageButton} ${styles.backButton}` : styles.pageButton}
                onSelect={props.onTransfer}
            >
                <div
                    className={styles.pageIcon}
                    style={{ maskImage: `url(Media/Glyphs/${props.transfer ? "ArrowLeft" : "Gear"}.svg)` }}
                />
                <div className={styles.pageText}>
                    {props.transfer ? t("BACK_TO_VEHICLES", "Back to the vehicles") : t("TRANSFER", "Manage values")}
                </div>
            </Button>
        </div>
    );
};

/** Seconds a status or an error stays (an error also goes with the next vehicle, category or page). */
const STATUS_SECONDS = 10;

/** Seconds until the next warning, if there are several. */
const WARNING_SECONDS = 5;

/**
 * All messages of the window in one place, so nothing moves when one appears: a question, else the last result or error,
 * else the warnings in turn.
 */
const StatusLine = (props: { transfer: boolean; question: string }) => {
    const t = useText();
    const message = useValue(message$);
    useEffect(() => {
        if (!message) {
            return;
        }

        const timer = setTimeout(() => trigger(GROUP, "clearMessage"), STATUS_SECONDS * 1000);
        return () => clearTimeout(timer);
    }, [message]);
    if (props.question) {
        return <StatusAlert text={props.question} />;
    }

    if (!message) {
        return <Warnings transfer={props.transfer} />;
    }

    if (message.startsWith("!")) {
        return <StatusAlert text={message.substring(1)} />;
    }

    // "KEY:number:title of the file that keeps the previous values" (the title may contain ":").
    const [key, count, ...rest] = message.split(":");
    const kept = rest.length > 0 && rest.join(":") ? " " + t("STATUS_KEPT", "Your previous values are in the import list: \"{0}\".", rest.join(":")) : "";
    const text =
        key === "REMOVED"
            ? t("STATUS_REMOVED", "{0} vehicles removed.", count)
            : key === "RESET_DONE"
            ? t("STATUS_RESET", "{0} entries set back to the default values.", count)
            : key === "RESET_ALL"
            ? t("STATUS_RESET_ALL", "{0} vehicles set back to the default values.", count) + kept
            : key === "EXPORTED"
            ? t("STATUS_EXPORTED", "Exported to {0}", count)
            : key === "REALISTIC"
            ? t("STATUS_REALISTIC", "Realistic values set for {0} vehicles.", count) + kept
            : key === "MODVALUES"
            ? t("STATUS_MODVALUES", "{0} vehicles from mods set to the game's standard.", count) + kept
            : key === "IMPORTED"
            ? t("STATUS_IMPORTED", "Values of {0} vehicles imported.", count) + kept
            : key === "CITY_ON"
            ? t("STATUS_CITY_ON", "This city now has its own values, starting as a copy of the values for all cities. They are stored when the city is saved.")
            : key === "CITY_OFF"
            ? t("STATUS_CITY_OFF", "This city uses the values for all cities again.") + kept
            : key === "DELETED"
            ? t("STATUS_DELETED", "File deleted.")
            : message;
    if (key === "SPEED_HIGH") {
        // Blue: only a note, the value is set.
        return (
            <div className={`${styles.status} ${styles.statusInfo}`}>
                {t("STATUS_SPEED_HIGH", "The typed speed is more than 1.5 times the game's value. Please read the \"i\" next to the speed.")}
            </div>
        );
    }

    return <div className={styles.status}>{text}</div>;
};
