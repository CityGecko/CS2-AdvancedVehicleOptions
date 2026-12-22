// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.UI.Binding;
using Game.Input;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Keys for the vehicle list: arrow up/down and space. In the game these move the camera and pause, so they belong
    /// to AVO only while the mouse is over the list page of the big window; everywhere else the game keeps them.
    /// </summary>
    public partial class VehicleUISystem
    {
        /// <summary>Seconds a key is held before it repeats, and between two repeats.</summary>
        private const float KeyDelay = 0.4f;
        private const float KeyRepeat = 0.1f;

        /// <summary>"count key": the count makes two equal keys in a row two changes.</summary>
        private ValueBinding<string> m_ListKey;
        private int m_KeyCount;
        private bool m_KeysWanted;
        private float m_RepeatAt;

        /// <summary>Game actions on space (pause): blocked as long as the keys belong to AVO.</summary>
        private InputBarrier m_SpaceBarrier;

        /// <summary>Game actions on the arrows (camera): blocked only while an arrow is held, so WASD keeps working.</summary>
        private InputBarrier m_ArrowBarrier;

        private void CreateKeyBindings()
        {
            AddBinding(m_ListKey = new ValueBinding<string>(kGroup, "listKey", string.Empty));
            AddBinding(new TriggerBinding<bool>(kGroup, "keysWanted", on => m_KeysWanted = on));
        }

        private void UpdateKeys()
        {
            Keyboard keyboard = Keyboard.current;
            bool active = m_KeysWanted && m_WindowOpen.value && !m_Small.value && keyboard != null && Game.Input.InputManager.instance != null;
            if (!active)
            {
                ReleaseKeys();
                return;
            }

            if (m_SpaceBarrier == null)
            {
                // Looked up by key, not by name: covers changed key bindings and other mods.
                m_SpaceBarrier = new InputBarrier("AVO space", ActionsOn("<Keyboard>/space"), Game.Input.InputManager.DeviceType.Keyboard, blocked: true);
                m_ArrowBarrier = new InputBarrier("AVO arrows", ActionsOn("<Keyboard>/upArrow", "<Keyboard>/downArrow"), Game.Input.InputManager.DeviceType.Keyboard);
            }

            m_ArrowBarrier.blocked = keyboard.upArrowKey.isPressed || keyboard.downArrowKey.isPressed;
            SendKey(keyboard.upArrowKey, "up", true);
            SendKey(keyboard.downArrowKey, "down", true);
            SendKey(keyboard.spaceKey, "space", false);
        }

        private void SendKey(KeyControl key, string name, bool repeats)
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (key.wasPressedThisFrame)
            {
                m_RepeatAt = now + KeyDelay;
            }
            else if (repeats && key.isPressed && now >= m_RepeatAt)
            {
                m_RepeatAt = now + KeyRepeat;
            }
            else
            {
                return;
            }

            m_ListKey.Update($"{++m_KeyCount} {name}");
        }

        private static List<ProxyAction> ActionsOn(params string[] paths) =>
            Game.Input.InputManager.instance.actions
                .Where(a => a.bindings.Any(b => b.isKeyboard && paths.Contains(b.path, StringComparer.OrdinalIgnoreCase)))
                .ToList();

        private void ReleaseKeys()
        {
            m_SpaceBarrier?.Dispose();
            m_ArrowBarrier?.Dispose();
            m_SpaceBarrier = null;
            m_ArrowBarrier = null;
        }

        protected override void OnDestroy()
        {
            ReleaseKeys();
            base.OnDestroy();
        }
    }
}
