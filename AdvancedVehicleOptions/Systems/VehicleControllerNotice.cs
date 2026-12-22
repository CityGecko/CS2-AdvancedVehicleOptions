// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using Colossal.UI.Binding;
using Colossal.PSI.Common;
using Game;
using Game.Modding;
using Game.PSI;
using Game.SceneFlow;
using Game.UI;
using Game.UI.Localization;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Vehicle Controller changes the same vehicle values (and, like SVS evo, the vehicles of service buildings).
    /// Once per game start, when the main menu or a city is ready, an entry with a warning sign goes into the game's
    /// notification list. Nothing opens by itself; a click on the entry opens a message box that recommends using only one
    /// of them. The box is drawn by the UI module (mods/vc-notice.tsx) in the game's dialog frame, because the game's own
    /// message box centres its text and has a one-line title.
    /// SVS evo has its own entry and box: each of our mods reports for itself.
    /// </summary>
    public partial class VehicleControllerNotice : UISystemBase
    {
        public const string VehicleControllerAssembly = "VehicleController";
        private const string kNotificationId = "AdvancedVehicleOptions.VehicleControllerConflict";
        // Copied next to the mod (csproj); the game serves each mod folder under coui://ui-mods/.
        private const string kThumbnail = "coui://ui-mods/notice/avo-notice.png";

        private static bool s_Shown;
        private bool m_Pending;
        // Locale ID of the title, the mod names below it (not translated) and the locale ID of the text. Empty body: no box.
        private ValueBinding<string> m_Title;
        private ValueBinding<string> m_Mods;
        private ValueBinding<string> m_Body;

        /// <summary>True if a code mod with this assembly name is enabled and loaded.</summary>
        public static bool IsModLoaded(string assemblyName)
        {
            try
            {
                ModManager manager = GameManager.instance?.modManager;
                if (manager == null) return false;
                foreach (ModManager.ModInfo info in manager)
                {
                    if (info.isLoaded && info.asset?.assembly?.GetName().Name == assemblyName)
                    {
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Mod.log.Warn(ex, $"Cannot check whether {assemblyName} is loaded");
            }

            return false;
        }

        public static bool VehicleControllerActive => IsModLoaded(VehicleControllerAssembly);

        protected override void OnCreate()
        {
            base.OnCreate();
            AddBinding(m_Title = new ValueBinding<string>(VehicleUISystem.kGroup, "vcNoticeTitle", string.Empty));
            AddBinding(m_Mods = new ValueBinding<string>(VehicleUISystem.kGroup, "vcNoticeMods", string.Empty));
            AddBinding(m_Body = new ValueBinding<string>(VehicleUISystem.kGroup, "vcNoticeBody", string.Empty));
            AddBinding(new TriggerBinding(VehicleUISystem.kGroup, "vcNoticeClose", () => m_Body.Update(string.Empty)));
        }

        protected override void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            if (!s_Shown && (mode == GameMode.MainMenu || mode == GameMode.Game))
            {
                m_Pending = true;
            }
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();
            if (!m_Pending) return;
            AppBindings app = GameManager.instance?.userInterface?.appBindings;
            if (app == null || !app.ready) return;

            m_Pending = false;
            s_Shown = true;
            if (!VehicleControllerActive) return;

            Mod.log.Info("Vehicle Controller is active: notification");
            NotificationSystem.Push(
                kNotificationId,
                title: LocalizedString.Value("Advanced Vehicle Options evo"),
                text: LocalizedString.Id(Localization.Id("CONFLICT_NOTIFICATION")),
                thumbnail: kThumbnail,
                progressState: ProgressState.Warning,
                onClicked: ShowBox);
        }

        /// <summary>Opens the message box (click on the notification). The entry stays, so the box can be opened again.</summary>
        private void ShowBox()
        {
            m_Title.Update(Localization.Id("CONFLICT_TITLE"));
            m_Mods.Update("Advanced Vehicle Options evo");
            m_Body.Update(Localization.Id("CONFLICT_AVO"));
        }
    }
}
