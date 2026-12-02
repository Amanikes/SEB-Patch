/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using SafeExamBrowser.Logging.Contracts;
using SafeExamBrowser.Monitoring.Contracts.Keyboard;
using SafeExamBrowser.Settings.Monitoring;
using SafeExamBrowser.WindowsApi.Contracts;
using SafeExamBrowser.WindowsApi.Contracts.Events;

namespace SafeExamBrowser.Monitoring.Keyboard
{
	public class KeyboardInterceptor : IKeyboardInterceptor
	{
		private static readonly IReadOnlyDictionary<string, Key> KeyAliases = new Dictionary<string, Key>(StringComparer.OrdinalIgnoreCase)
		{
			{ "0", Key.D0 },
			{ "1", Key.D1 },
			{ "2", Key.D2 },
			{ "3", Key.D3 },
			{ "4", Key.D4 },
			{ "5", Key.D5 },
			{ "6", Key.D6 },
			{ "7", Key.D7 },
			{ "8", Key.D8 },
			{ "9", Key.D9 },
			{ "Backspace", Key.Back },
			{ "Del", Key.Delete },
			{ "Enter", Key.Enter },
			{ "Esc", Key.Escape },
			{ "Ins", Key.Insert },
			{ "Minus", Key.OemMinus },
			{ "PgDn", Key.PageDown },
			{ "PgUp", Key.PageUp },
			{ "Plus", Key.OemPlus },
			{ "Space", Key.Space }
		};

		private static readonly HashSet<Key> ModifierKeys = new HashSet<Key>
		{
			Key.LeftAlt,
			Key.RightAlt,
			Key.LeftCtrl,
			Key.RightCtrl,
			Key.LeftShift,
			Key.RightShift
		};

		private readonly GodModeShortcut? godModeShortcut;
		private bool godModeActive;
		private bool leftShiftPressed;
		private bool rightShiftPressed;
		private Guid? hookId;
		private readonly ILogger logger;
		private readonly INativeMethods nativeMethods;
		private readonly KeyboardSettings settings;

		public event GodModeRequestedEventHandler GodModeRequested;

		public KeyboardInterceptor(ILogger logger, INativeMethods nativeMethods, KeyboardSettings settings)
		{
			this.logger = logger;
			this.nativeMethods = nativeMethods;
			this.settings = settings;
			this.godModeShortcut = ParseGodModeShortcut(settings?.GodModeKey);
		}

		public void SetGodModeActive(bool active)
		{
			godModeActive = active;
		}

		public void Start()
		{
			hookId = nativeMethods.RegisterKeyboardHook(KeyboardHookCallback);
		}

		public void Stop()
		{
			if (hookId.HasValue)
			{
				nativeMethods.DeregisterKeyboardHook(hookId.Value);
			}
		}

		private bool KeyboardHookCallback(int keyCode, KeyModifier modifier, KeyState state)
		{
			var block = false;
			var key = KeyInterop.KeyFromVirtualKey(keyCode);

			if (key == Key.LeftShift)
			{
				leftShiftPressed = state == KeyState.Pressed;
			}
			else if (key == Key.RightShift)
			{
				rightShiftPressed = state == KeyState.Pressed;
			}

			var shiftPressed = leftShiftPressed || rightShiftPressed;

			// The God mode shortcut must be checked before the general blocking rules below, so configured shortcuts (e.g. Ctrl + X) still work when blocked.
			if (godModeShortcut.HasValue && godModeShortcut.Value.Matches(key, modifier, shiftPressed, state))
			{
				logger.Info($"God mode requested via '{godModeShortcut.Value.Display}'.");

				Task.Run(() => GodModeRequested?.Invoke());

				return true;
			}

			block |= key == Key.Apps;
			block |= key == Key.Escape && modifier == KeyModifier.None && !settings.AllowEsc;
			block |= key == Key.F1 && !settings.AllowF1;
			block |= key == Key.F2 && !settings.AllowF2;
			block |= key == Key.F3 && !settings.AllowF3;
			block |= key == Key.F4 && !settings.AllowF4;
			block |= key == Key.F5 && !settings.AllowF5;
			block |= key == Key.F6 && !settings.AllowF6;
			block |= key == Key.F7 && !settings.AllowF7;
			block |= key == Key.F8 && !settings.AllowF8;
			block |= key == Key.F9 && !settings.AllowF9;
			block |= key == Key.F10 && !settings.AllowF10;
			block |= key == Key.F11 && !settings.AllowF11;
			block |= key == Key.F12 && !settings.AllowF12;
			block |= key == Key.LWin && !settings.AllowSystemKey;
			block |= key == Key.PrintScreen && !settings.AllowPrintScreen && !godModeActive;
			block |= key == Key.RWin && !settings.AllowSystemKey;

			block |= modifier.HasFlag(KeyModifier.Alt) && key == Key.Escape && !settings.AllowAltEsc;
			block |= modifier.HasFlag(KeyModifier.Alt) && key == Key.F4 && !settings.AllowAltF4;
			block |= modifier.HasFlag(KeyModifier.Alt) && key == Key.Space;
			block |= modifier.HasFlag(KeyModifier.Alt) && key == Key.Tab;

			block |= modifier.HasFlag(KeyModifier.Ctrl) && key == Key.C && !settings.AllowCtrlC && !godModeActive;
			block |= modifier.HasFlag(KeyModifier.Ctrl) && key == Key.Escape && !settings.AllowCtrlEsc;
			block |= modifier.HasFlag(KeyModifier.Ctrl) && key == Key.V && !settings.AllowCtrlV && !godModeActive;
			block |= modifier.HasFlag(KeyModifier.Ctrl) && key == Key.X && !settings.AllowCtrlX;

			block |= modifier.HasFlag(KeyModifier.Injected) && !settings.AllowInjected;

			if (block)
			{
				Log(key, keyCode, modifier, state);
			}

			return block;
		}

		private void Log(Key key, int keyCode, KeyModifier modifier, KeyState state)
		{
			var modifierFlags = Enum.GetValues(typeof(KeyModifier)).OfType<KeyModifier>().Where(m => m != KeyModifier.None && modifier.HasFlag(m));
			var modifiers = modifierFlags.Any() ? String.Join(" + ", modifierFlags) + " + " : string.Empty;

			logger.Info($"Blocked '{modifiers}{key}' ({key} = {keyCode}) when {state.ToString().ToLower()}.");
		}

		private GodModeShortcut? ParseGodModeShortcut(string shortcut)
		{
			if (string.IsNullOrWhiteSpace(shortcut) || shortcut.Trim().Equals("None", StringComparison.OrdinalIgnoreCase))
			{
				logger.Info("God mode shortcut is disabled.");
				return null;
			}

			var requireAlt = false;
			var requireCtrl = false;
			var requireShift = false;
			var primaryKey = Key.None;

			foreach (var rawToken in shortcut.Split('+'))
			{
				var token = rawToken.Trim();

				if (string.IsNullOrEmpty(token))
				{
					logger.Warn($"Invalid God mode shortcut '{shortcut}': empty key token.");
					return null;
				}

				if (token.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || token.Equals("Control", StringComparison.OrdinalIgnoreCase))
				{
					requireCtrl = true;
				}
				else if (token.Equals("Shift", StringComparison.OrdinalIgnoreCase))
				{
					requireShift = true;
				}
				else if (token.Equals("Alt", StringComparison.OrdinalIgnoreCase))
				{
					requireAlt = true;
				}
				else if (primaryKey == Key.None && TryParsePrimaryKey(token, out var parsedKey))
				{
					primaryKey = parsedKey;
				}
				else
				{
					logger.Warn($"Invalid God mode shortcut '{shortcut}': unrecognized or duplicate key '{token}'.");
					return null;
				}
			}

			if (primaryKey == Key.None)
			{
				logger.Warn($"Invalid God mode shortcut '{shortcut}': missing primary key.");
				return null;
			}

			var parsed = new GodModeShortcut(primaryKey, requireCtrl, requireAlt, requireShift);

			logger.Debug($"Configured God mode shortcut: '{parsed.Display}'.");

			return parsed;
		}

		private static bool TryParsePrimaryKey(string token, out Key key)
		{
			if (KeyAliases.TryGetValue(token, out key))
			{
				return true;
			}

			// Reject raw numeric strings so Enum.TryParse doesn't interpret them as integer enum values (e.g. "1" -> Key.Cancel).
			if (!int.TryParse(token, out _) && Enum.TryParse(token, true, out key) && key != Key.None && !ModifierKeys.Contains(key))
			{
				return true;
			}

			key = Key.None;
			return false;
		}

		private readonly struct GodModeShortcut
		{
			internal Key Key { get; }
			internal bool Ctrl { get; }
			internal bool Alt { get; }
			internal bool Shift { get; }
			internal string Display { get; }

			internal GodModeShortcut(Key key, bool ctrl, bool alt, bool shift)
			{
				Key = key;
				Ctrl = ctrl;
				Alt = alt;
				Shift = shift;

				var parts = new List<string>();
				if (ctrl) parts.Add("Ctrl");
				if (alt) parts.Add("Alt");
				if (shift) parts.Add("Shift");
				parts.Add(key.ToString());
				Display = string.Join(" + ", parts);
			}

			internal bool Matches(Key key, KeyModifier modifier, bool shiftPressed, KeyState state)
			{
				return state == KeyState.Pressed
					&& key == Key
					&& modifier.HasFlag(KeyModifier.Ctrl) == Ctrl
					&& modifier.HasFlag(KeyModifier.Alt) == Alt
					&& shiftPressed == Shift;
			}
		}
	}
}
