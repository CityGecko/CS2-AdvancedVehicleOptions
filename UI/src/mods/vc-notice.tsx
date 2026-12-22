// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

import { bindValue, trigger, useValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import { getModule } from "cs2/modding";
import { Button } from "cs2/ui";
import { GROUP } from "./shared";
import styles from "./vc-notice.module.scss";

// The game's dialog frame and its styles, as in its own message box. Our text is left-aligned, which that box cannot do.
const Dialog: any = getModule("game-ui/common/panel/dialog/dialog.tsx", "Dialog");
const dialogClasses: any = getModule("game-ui/common/panel/dialog/dialog.module.scss", "classes");
const dialogButton: any = getModule("game-ui/common/input/button/themes/dialog-button.module.scss", "classes");

const title$ = bindValue<string>(GROUP, "vcNoticeTitle", "");
const mods$ = bindValue<string>(GROUP, "vcNoticeMods", "");
const body$ = bindValue<string>(GROUP, "vcNoticeBody", "");

const isBullet = (line?: string) => !!line && line.startsWith("\u2022");

/** Blank line: new paragraph. Lines inside a paragraph stay together; a bullet list gets a gap above it. */
const Paragraphs = ({ text }: { text: string }) => (
    <>
        {text.split(/\r?\n\s*\r?\n/).map((block, i) => {
            const lines = block.split(/\r?\n/);
            return (
                <div key={i} className={styles.paragraph}>
                    {lines.map((line, j) => (
                        <div
                            key={j}
                            className={isBullet(line) ? (j > 0 && !isBullet(lines[j - 1]) ? `${styles.bullet} ${styles.listStart}` : styles.bullet) : undefined}
                        >
                            {line}
                        </div>
                    ))}
                </div>
            );
        })}
    </>
);

/** Compatibility warning when Vehicle Controller is active (see Systems/VehicleControllerNotice.cs). In the menu and in the city. */
export const VehicleControllerNotice = () => {
    const { translate } = useLocalization();
    const title = useValue(title$);
    const mods = useValue(mods$);
    const body = useValue(body$);
    if (!body || !Dialog) return null;

    const close = () => trigger(GROUP, "vcNoticeClose");
    return (
        <Dialog
            title={
                <div className={styles.title}>
                    <div>{translate(title, "Compatibility warning")}</div>
                    <div className={styles.mods}>
                        {mods.split("\n").map((line, i) => (
                            <div key={i}>{line}</div>
                        ))}
                    </div>
                </div>
            }
            buttons={
                <div className={`${dialogClasses?.buttons ?? ""} ${styles.buttons}`}>
                    <Button theme={dialogButton} className={`${dialogClasses?.buttonOk ?? ""} ${styles.okButton}`} onSelect={close}>
                        {translate("Common.OK", "OK")}
                    </Button>
                </div>
            }
            onClose={close}
        >
            <div className={styles.body}>
                <Paragraphs text={translate(body, "") ?? ""} />
            </div>
        </Dialog>
    );
};
