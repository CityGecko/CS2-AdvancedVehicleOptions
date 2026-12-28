// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

import { useEffect, useState } from "react";
import { bindValue, trigger, useValue } from "cs2/api";
import { Button, Scrollable } from "cs2/ui";
import { cityValues$, ConfirmButton, converterFor, fieldText, format, GROUP, useText, VehicleIcon } from "./shared";
import { useUnits } from "./units";
import styles from "./avo-window.module.scss";

interface ExportFile {
    file: string;
    /** The player's note what the values are for (may be empty). */
    tag: string;
    date: string;
    count: number;
    readable: boolean;
    /** Built into AVO (realistic values, game standard for mod vehicles), not a file. */
    builtIn: boolean;
}

interface ExportVehicle {
    name: string;
    displayName: string;
    category: string;
    icon: string;
    /** false: missing DLC or asset. */
    loaded: boolean;
    numbers: { key: string; value: number }[];
    spawnOff: boolean;
    sizeClass: string;
    goods: boolean;
    colors: boolean;
}

interface ExportContent extends ExportFile {
    vehicles: ExportVehicle[];
}

/** The built-in entry that limits vehicles from mods to the game's values. */
const GAME_STANDARD = "*gamestandard";

/** Option: values are kept as a file before they are replaced. */
const autoBackup$ = bindValue<boolean>(GROUP, "autoBackup", true);
const exportFiles$ = bindValue<ExportFile[]>(GROUP, "exportFiles", []);
const exportFile$ = bindValue<ExportContent | null>(GROUP, "exportFile", null);

/** "Manage values" page (all cities or this city, export, import): takes the place of the vehicle list and the values in the big window. */
export const TransferPanel = (props: { onQuestion: (text: string) => void }) => {
    // The folder is read when the page opens: files may have been added by hand.
    useEffect(() => trigger(GROUP, "readExports"), []);
    return (
        <>
            <div className={styles.left}>
                <ScopeBox onQuestion={props.onQuestion} />
                <ExportBox />
                <FileList />
            </div>
            <FileContent />
        </>
    );
};

/** Values for all cities or only for this one. */
const ScopeBox = (props: { onQuestion: (text: string) => void }) => {
    const t = useText();
    const city = useValue(cityValues$);
    const backup = useValue(autoBackup$);
    // Back to "all cities" drops the city's own values: ask once (second click within 6 s).
    const [asking, setAsking] = useState(false);
    useEffect(() => {
        if (!asking) {
            return;
        }

        const timer = setTimeout(() => setAsking(false), 6000);
        return () => clearTimeout(timer);
    }, [asking]);
    // The question is shown in the status at the bottom, so nothing moves here.
    useEffect(() => {
        props.onQuestion(
            !asking
                ? ""
                : backup
                ? t("SCOPE_ASK", "This city then uses the values for all cities. Its own values are kept in the import list.")
                : t("SCOPE_ASK_LOST", "This city then uses the values for all cities. Its own values are lost (automatic backup is off).")
        );
        return () => props.onQuestion("");
    }, [asking, backup]);
    const choose = (on: boolean) => {
        if (on === city) {
            setAsking(false);
        } else if (!on && !asking) {
            setAsking(true);
        } else {
            setAsking(false);
            trigger(GROUP, "useCityValues", on);
        }
    };
    // Same look as every other question of the window: red, "Click again".
    const button = (on: boolean, label: string) => {
        const armed = asking && !on;
        return (
            <Button
                variant="flat"
                className={`${armed ? styles.actionArmed : on === city ? styles.scopeSelected : styles.action} ${styles.scopeButton}`}
                onSelect={() => choose(on)}
            >
                {armed ? t("CONFIRM", "Click again") : label}
            </Button>
        );
    };
    return (
        <div className={styles.exportBox}>
            <div className={styles.groupTitle}>{t("SCOPE_TITLE", "My changes are for")}</div>
            <div className={styles.buttonRow}>
                {button(false, t("SCOPE_ALL", "All cities"))}
                {button(true, t("SCOPE_CITY", "This city only"))}
            </div>
            <div className={styles.scopeHint}>
                {city
                    ? t("SCOPE_CITY_HINT", "This city has its own values. They are saved with the city.")
                    : t("SCOPE_ALL_HINT", "Every city without its own values uses these.")}
            </div>
        </div>
    );
};

const ExportBox = () => {
    const t = useText();
    const [tag, setTag] = useState("");
    return (
        <div className={styles.exportBox}>
            <div className={styles.groupTitle}>{t("EXPORT_TITLE", "Export")}</div>
            <div className={styles.itemSub}>{t("EXPORT_HINT", "Writes all your changes to a file. The tag tells you later what they are for.")}</div>
            <div className={styles.searchBox}>
                <input className={styles.search} type="text" maxLength={100} value={tag} onChange={(e) => setTag(e.target.value)} />
                {tag ? null : <div className={styles.searchHint}>{t("TAG", "Tag, e.g. \"Slower buses for the old town\"")}</div>}
            </div>
            <div className={styles.buttonRow}>
                <Button
                    variant="flat"
                    className={styles.action}
                    onSelect={() => {
                        trigger(GROUP, "export", tag);
                        setTag("");
                    }}
                >
                    {t("EXPORT", "Export my changes")}
                </Button>
            </div>
        </div>
    );
};

const FileList = () => {
    const t = useText();
    const files = useValue(exportFiles$);
    const chosen = useValue(exportFile$);
    return (
        <>
            <div className={styles.groupTitle}>{t("IMPORT_TITLE", "Import")}</div>
            <Scrollable className={styles.list} vertical={true} trackVisibility="reserve">
                {files.map((f) => (
                    <div
                        key={f.file}
                        className={f.file === chosen?.file ? styles.itemSelected : styles.item}
                        onClick={() => trigger(GROUP, "chooseExport", f.file)}
                    >
                        {f.builtIn ? <div className={styles.builtInIcon} style={{ maskImage: "url(Media/Glyphs/Gear.svg)" }} /> : null}
                        <div className={styles.grow}>
                            <div className={styles.itemName}>
                                {f.file === GAME_STANDARD
                                    ? t("MODVALUES", "Workshop mod vehicles at game standard")
                                    : f.builtIn
                                    ? t("REALISTIC", "Realistic values")
                                    : f.tag || f.file}
                            </div>
                            <div className={styles.itemSub}>
                                {f.builtIn
                                    ? `${t("REALISTIC_SUB", "Built into AVO")}  ·  ${t("VEHICLE_COUNT", "{0} vehicles", f.count)}`
                                    : f.readable
                                    ? `${f.date}  ·  ${t("VEHICLE_COUNT", "{0} vehicles", f.count)}`
                                    : t("NOT_READABLE", "This file cannot be read")}
                            </div>
                        </div>
                    </div>
                ))}
            </Scrollable>
            <div className={styles.categoryActions}>
                <div className={styles.buttonRow}>
                    <Button variant="flat" className={styles.action} onSelect={() => trigger(GROUP, "openExportFolder")}>
                        {t("OPEN_FOLDER", "Open folder")}
                    </Button>
                    <Button variant="flat" className={styles.action} onSelect={() => trigger(GROUP, "readExports")}>
                        {t("REFRESH", "Refresh list")}
                    </Button>
                </div>
            </div>
        </>
    );
};

const FileContent = () => {
    const t = useText();
    const f = useValue(exportFile$);
    const backup = useValue(autoBackup$);
    if (!f) {
        return <div className={styles.right} />;
    }

    if (f.file === GAME_STANDARD) {
        return <GameStandardContent f={f} backup={backup} />;
    }

    if (f.builtIn) {
        return <RealisticContent f={f} backup={backup} />;
    }

    const missing = f.vehicles.filter((v) => !v.loaded).length;
    return (
        <div className={styles.right}>
            <div className={styles.header}>
                <div className={styles.grow}>
                    <TagField f={f} />
                    <div className={styles.itemSub}>{[f.date, f.file].join("  ·  ")}</div>
                </div>
            </div>
            <Scrollable className={styles.options} vertical={true} trackVisibility="reserve">
                {f.vehicles.map((v) => (
                    <VehicleRow key={v.name} v={v} />
                ))}
            </Scrollable>
            <div className={styles.footer}>
                <div className={styles.counts}>
                    {f.readable
                        ? backup
                            ? t("IMPORT_HINT", "Import replaces all your current changes by the ones above. Your current changes are kept as a file in the list.")
                            : t("IMPORT_HINT_LOST", "Import replaces all your current changes by the ones above. They are lost if you did not export them (automatic backup is off).")
                        : t("NOT_READABLE", "This file cannot be read")}
                </div>
                {missing > 0 ? (
                    <div className={styles.counts}>
                        {t("IMPORT_MISSING", "{0} of them are not in your game (DLC or asset missing). Their values are kept for later.", missing)}
                    </div>
                ) : null}
                <div className={styles.buttonRow}>
                    {/* Import is on the right, above "Back to the vehicles": the usual next click. */}
                    <ConfirmButton label={t("DELETE_FILE", "Delete file")} onConfirm={() => trigger(GROUP, "deleteExport", f.file)} />
                    <ConfirmButton
                        label={t("IMPORT", "Import settings")}
                        disabled={f.count === 0}
                        onConfirm={() => trigger(GROUP, "import", f.file)}
                    />
                </div>
            </div>
        </div>
    );
};

/** AVO's realistic values: same preview as a file, but they only replace speed, acceleration and braking. */
const RealisticContent = (props: { f: ExportContent; backup: boolean }) => {
    const t = useText();
    const f = props.f;
    return (
        <div className={styles.right}>
            <div className={styles.header}>
                <div className={styles.grow}>
                    <div className={styles.headerName}>{t("REALISTIC", "Realistic values")}</div>
                    <div className={styles.itemSub}>
                        {t("REALISTIC_HINT", "For a bigger challenge: calmer acceleration and braking, and realistic max speeds where the game is faster than reality (bicycles, trams, subways, cargo trains, ships). Cars drive about an eighth slower on average.")}
                    </div>
                </div>
            </div>
            <Scrollable className={styles.options} vertical={true} trackVisibility="reserve">
                {f.vehicles.map((v) => (
                    <VehicleRow key={v.name} v={v} />
                ))}
            </Scrollable>
            <div className={styles.footer}>
                <div className={styles.counts}>
                    {t("REALISTIC_KEEPS", "Only these three values are replaced. Your other changes (capacity, colours, spawning ...) stay.")}
                    {props.backup ? " " + t("REALISTIC_BACKUP", "A backup is made first.") : ""}
                </div>
                <div className={styles.buttonRow}>
                    <ConfirmButton
                        label={t("REALISTIC_APPLY", "Apply realistic values")}
                        disabled={f.count === 0}
                        onConfirm={() => trigger(GROUP, "applyRealistic")}
                    />
                </div>
            </div>
        </div>
    );
};

/** Vehicles from mods above the game's values: which ones, and what they are limited to. */
const GameStandardContent = (props: { f: ExportContent; backup: boolean }) => {
    const t = useText();
    const f = props.f;
    return (
        <div className={styles.right}>
            <div className={styles.header}>
                <div className={styles.grow}>
                    <div className={styles.headerName}>{t("MODVALUES", "Workshop mod vehicles at game standard")}</div>
                    <div className={styles.itemSub}>
                        {t("MODVALUES_HINT", "Workshop vehicles get at most the speed, acceleration, braking, turning and suspension stiffness of the game's own vehicles of the same kind. Only values that differ are listed.")}
                    </div>
                </div>
            </div>
            <Scrollable className={styles.options} vertical={true} trackVisibility="reserve">
                {f.vehicles.map((v) => (
                    <VehicleRow key={v.name} v={v} />
                ))}
            </Scrollable>
            <div className={styles.footer}>
                <div className={styles.counts}>
                    {f.count === 0
                        ? t("MODVALUES_NONE", "No workshop vehicle is above the game's values.")
                        : t("MODVALUES_KEEPS", "Only the values shown are replaced. All your other changes stay.") +
                          (props.backup ? " " + t("REALISTIC_BACKUP", "A backup is made first.") : "")}
                </div>
                <div className={styles.buttonRow}>
                    <ConfirmButton
                        label={t("MODVALUES_APPLY", "Apply game standard")}
                        disabled={f.count === 0}
                        onConfirm={() => trigger(GROUP, "applyGameStandard")}
                    />
                </div>
            </div>
        </div>
    );
};

/** The tag of the chosen file; it can be corrected here (Enter or leaving the field saves it in the file). */
const TagField = (props: { f: ExportContent }) => {
    const t = useText();
    const f = props.f;
    const [text, setText] = useState(f.tag);
    useEffect(() => setText(f.tag), [f.file, f.tag]);
    if (!f.readable) {
        return <div className={styles.headerName}>{f.file}</div>;
    }

    return (
        <div className={styles.tagBox}>
            <input
                className={styles.tagInput}
                type="text"
                maxLength={100}
                value={text}
                onChange={(e) => setText(e.target.value)}
                onBlur={() => text.trim() !== f.tag && trigger(GROUP, "renameExport", f.file, text)}
                onKeyDown={(e) => {
                    if (e.key === "Enter") {
                        (e.target as HTMLInputElement).blur();
                    }
                }}
            />
            {text ? null : <div className={styles.tagHint}>{t("NO_TAG", "No tag - type one here")}</div>}
        </div>
    );
};

/** One vehicle of the file with its changes in one line, in the units of the game's options. */
const VehicleRow = (props: { v: ExportVehicle }) => {
    const t = useText();
    const units = useUnits();
    const v = props.v;
    const changes = v.numbers.map((n) => {
        const field = fieldText(n.key, v.category);
        const converter = converterFor(units, n.key);
        const value = converter ? converter.format(n.value) : format(n.value);
        return `${t(field.key, field.label)} ${value} ${converter ? converter.unit : field.unitKey ? t(field.unitKey, field.unit) : field.unit}`.trim();
    });
    if (v.spawnOff) changes.push(t("INFO_SPAWN_OFF", "Spawning off"));
    if (v.sizeClass) changes.push(`${t("FIELD_SIZECLASS", "Size class")} ${t("SIZE_" + v.sizeClass.toUpperCase(), v.sizeClass)}`);
    if (v.goods) changes.push(t("GROUP_GOODS", "Goods"));
    if (v.colors) changes.push(t("GROUP_COLORS", "Colours"));
    return (
        <div className={v.loaded ? styles.item : `${styles.item} ${styles.spawnOff}`}>
            <VehicleIcon className={styles.itemIcon} v={v} />
            <div className={styles.grow}>
                <div className={styles.itemName}>{v.displayName}</div>
                <div className={styles.itemSub}>{(v.loaded ? changes : [t("NOT_IN_GAME", "Not in your game"), ...changes]).join("  ·  ")}</div>
            </div>
        </div>
    );
};
