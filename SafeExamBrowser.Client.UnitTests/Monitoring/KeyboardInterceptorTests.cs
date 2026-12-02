/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Threading;
using System.Windows.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SafeExamBrowser.Logging.Contracts;
using SafeExamBrowser.Monitoring.Keyboard;
using SafeExamBrowser.Settings.Monitoring;
using SafeExamBrowser.WindowsApi.Contracts;
using SafeExamBrowser.WindowsApi.Contracts.Events;

namespace SafeExamBrowser.Client.UnitTests.Monitoring
{
	[TestClass]
	public class KeyboardInterceptorTests
	{
		private KeyboardHookCallback callback;
		private Mock<ILogger> logger;
		private Mock<INativeMethods> nativeMethods;

		[TestInitialize]
		public void Initialize()
		{
			logger = new Mock<ILogger>();
			nativeMethods = new Mock<INativeMethods>();
			nativeMethods
				.Setup(n => n.RegisterKeyboardHook(It.IsAny<KeyboardHookCallback>()))
				.Callback<KeyboardHookCallback>(cb => callback = cb);
		}

		[TestMethod]
		public void MustTriggerDefaultGodModeShortcut()
		{
			var settings = new KeyboardSettings();
			var sut = CreateAndStart(settings);
			var signal = new ManualResetEventSlim();

			sut.GodModeRequested += () => signal.Set();

			PressKey(Key.LeftShift);
			var blocked = callback(KeyInterop.VirtualKeyFromKey(Key.X), KeyModifier.Ctrl, KeyState.Pressed);

			Assert.IsTrue(blocked);
			Assert.IsTrue(signal.Wait(1000));
		}

		[TestMethod]
		public void MustTriggerCustomShortcutWithAltAndDigit()
		{
			var settings = new KeyboardSettings { GodModeKey = "Ctrl+Alt+1" };
			var sut = CreateAndStart(settings);
			var signal = new ManualResetEventSlim();

			sut.GodModeRequested += () => signal.Set();

			var blocked = callback(KeyInterop.VirtualKeyFromKey(Key.D1), KeyModifier.Ctrl | KeyModifier.Alt, KeyState.Pressed);

			Assert.IsTrue(blocked);
			Assert.IsTrue(signal.Wait(1000));
		}

		[TestMethod]
		public void MustRequireExactModifiersForConfiguredShortcut()
		{
			var settings = new KeyboardSettings { GodModeKey = "Ctrl+G" };
			var sut = CreateAndStart(settings);
			var requested = false;

			sut.GodModeRequested += () => requested = true;

			PressKey(Key.LeftShift);
			var blocked = callback(KeyInterop.VirtualKeyFromKey(Key.G), KeyModifier.Ctrl, KeyState.Pressed);

			Assert.IsFalse(blocked);
			Assert.IsFalse(requested);
		}

		[TestMethod]
		public void MustTriggerSingleFunctionKeyEvenWhenBlocked()
		{
			var settings = new KeyboardSettings { GodModeKey = "F9", AllowF9 = false };
			var sut = CreateAndStart(settings);
			var signal = new ManualResetEventSlim();

			sut.GodModeRequested += () => signal.Set();

			var blocked = callback(KeyInterop.VirtualKeyFromKey(Key.F9), KeyModifier.None, KeyState.Pressed);

			Assert.IsTrue(blocked);
			Assert.IsTrue(signal.Wait(1000));
		}

		[TestMethod]
		public void MustDisableGodModeWhenKeyIsEmptyOrNone()
		{
			foreach (var disabledValue in new[] { "", "  ", "None", null })
			{
				var settings = new KeyboardSettings { GodModeKey = disabledValue, AllowCtrlX = true };
				var sut = CreateAndStart(settings);
				var requested = false;

				sut.GodModeRequested += () => requested = true;

				PressKey(Key.LeftShift);
				var blocked = callback(KeyInterop.VirtualKeyFromKey(Key.X), KeyModifier.Ctrl, KeyState.Pressed);

				Assert.IsFalse(blocked);
				Assert.IsFalse(requested);
			}
		}

		[TestMethod]
		public void MustIgnoreInvalidShortcutConfiguration()
		{
			var settings = new KeyboardSettings { GodModeKey = "Ctrl+Shift", AllowCtrlX = true };
			var sut = CreateAndStart(settings);
			var requested = false;

			sut.GodModeRequested += () => requested = true;

			PressKey(Key.LeftShift);
			var blocked = callback(KeyInterop.VirtualKeyFromKey(Key.X), KeyModifier.Ctrl, KeyState.Pressed);

			Assert.IsFalse(blocked);
			Assert.IsFalse(requested);
		}

		[TestMethod]
		public void MustBlockClipboardShortcutsByDefault()
		{
			var settings = new KeyboardSettings { AllowCtrlC = false, AllowCtrlV = false };
			CreateAndStart(settings);

			Assert.IsTrue(callback(KeyInterop.VirtualKeyFromKey(Key.C), KeyModifier.Ctrl, KeyState.Pressed));
			Assert.IsTrue(callback(KeyInterop.VirtualKeyFromKey(Key.V), KeyModifier.Ctrl, KeyState.Pressed));
		}

		[TestMethod]
		public void MustAllowClipboardShortcutsWhileGodModeIsActive()
		{
			var settings = new KeyboardSettings { AllowCtrlC = false, AllowCtrlV = false, AllowPrintScreen = false };
			var sut = CreateAndStart(settings);

			sut.SetGodModeActive(true);

			Assert.IsFalse(callback(KeyInterop.VirtualKeyFromKey(Key.C), KeyModifier.Ctrl, KeyState.Pressed));
			Assert.IsFalse(callback(KeyInterop.VirtualKeyFromKey(Key.V), KeyModifier.Ctrl, KeyState.Pressed));
			Assert.IsFalse(callback(KeyInterop.VirtualKeyFromKey(Key.PrintScreen), KeyModifier.None, KeyState.Pressed));

			sut.SetGodModeActive(false);

			Assert.IsTrue(callback(KeyInterop.VirtualKeyFromKey(Key.C), KeyModifier.Ctrl, KeyState.Pressed));
			Assert.IsTrue(callback(KeyInterop.VirtualKeyFromKey(Key.V), KeyModifier.Ctrl, KeyState.Pressed));
			Assert.IsTrue(callback(KeyInterop.VirtualKeyFromKey(Key.PrintScreen), KeyModifier.None, KeyState.Pressed));
		}

		private KeyboardInterceptor CreateAndStart(KeyboardSettings settings)
		{
			var interceptor = new KeyboardInterceptor(logger.Object, nativeMethods.Object, settings);
			interceptor.Start();
			return interceptor;
		}

		private void PressKey(Key key)
		{
			callback(KeyInterop.VirtualKeyFromKey(key), KeyModifier.None, KeyState.Pressed);
		}
	}
}
