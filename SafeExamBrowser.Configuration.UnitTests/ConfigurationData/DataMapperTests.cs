/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SafeExamBrowser.Configuration.ConfigurationData;
using SafeExamBrowser.Settings;

namespace SafeExamBrowser.Configuration.UnitTests.ConfigurationData
{
	[TestClass]
	public class DataMapperTests
	{
		private DataMapper sut;

		[TestInitialize]
		public void Initialize()
		{
			sut = new DataMapper();
		}

		[TestMethod]
		public void MustHaveExpectedGodModeDefaults()
		{
			var settings = new AppSettings();

			Assert.AreEqual("Ctrl+Shift+X", settings.Keyboard.GodModeKey);
			Assert.AreEqual(200, settings.Browser.GodModeWindowWidth);
			Assert.AreEqual(200, settings.Browser.GodModeWindowHeight);
			Assert.AreEqual(30, settings.Browser.GodModeWindowOpacity);
		}

		[TestMethod]
		public void MustMapGodModeKey()
		{
			var settings = new AppSettings();
			var raw = new Dictionary<string, object>
			{
				{ Keys.Keyboard.GodModeKey, "Ctrl+Alt+G" }
			};

			sut.Map(raw, settings);

			Assert.AreEqual("Ctrl+Alt+G", settings.Keyboard.GodModeKey);
		}

		[TestMethod]
		public void MustMapNullGodModeKeyToDisable()
		{
			var settings = new AppSettings();
			var raw = new Dictionary<string, object>
			{
				{ Keys.Keyboard.GodModeKey, null }
			};

			sut.Map(raw, settings);

			Assert.IsNull(settings.Keyboard.GodModeKey);
		}

		[TestMethod]
		public void MustMapGodModeWindowSizeFromIntegers()
		{
			var settings = new AppSettings();
			var raw = new Dictionary<string, object>
			{
				{ Keys.Browser.GodModeWindowWidth, 500 },
				{ Keys.Browser.GodModeWindowHeight, 350 }
			};

			sut.Map(raw, settings);

			Assert.AreEqual(500, settings.Browser.GodModeWindowWidth);
			Assert.AreEqual(350, settings.Browser.GodModeWindowHeight);
		}

		[TestMethod]
		public void MustMapGodModeWindowSizeFromStrings()
		{
			var settings = new AppSettings();
			var raw = new Dictionary<string, object>
			{
				{ Keys.Browser.GodModeWindowWidth, "640" },
				{ Keys.Browser.GodModeWindowHeight, "480" }
			};

			sut.Map(raw, settings);

			Assert.AreEqual(640, settings.Browser.GodModeWindowWidth);
			Assert.AreEqual(480, settings.Browser.GodModeWindowHeight);
		}

		[TestMethod]
		public void MustIgnoreInvalidGodModeWindowSize()
		{
			var settings = new AppSettings();
			var raw = new Dictionary<string, object>
			{
				{ Keys.Browser.GodModeWindowWidth, 0 },
				{ Keys.Browser.GodModeWindowHeight, -100 }
			};

			sut.Map(raw, settings);

			Assert.AreEqual(200, settings.Browser.GodModeWindowWidth);
			Assert.AreEqual(200, settings.Browser.GodModeWindowHeight);
		}

		[TestMethod]
		public void MustMapGodModeWindowOpacityFromIntegerAndString()
		{
			var settingsFromInt = new AppSettings();
			var settingsFromString = new AppSettings();

			sut.Map(new Dictionary<string, object> { { Keys.Browser.GodModeWindowOpacity, 75 } }, settingsFromInt);
			sut.Map(new Dictionary<string, object> { { Keys.Browser.GodModeWindowOpacity, "55" } }, settingsFromString);

			Assert.AreEqual(75, settingsFromInt.Browser.GodModeWindowOpacity);
			Assert.AreEqual(55, settingsFromString.Browser.GodModeWindowOpacity);
		}

		[TestMethod]
		public void MustIgnoreOutOfRangeGodModeWindowOpacity()
		{
			var settingsZero = new AppSettings();
			var settingsOver = new AppSettings();
			var settingsNegative = new AppSettings();

			sut.Map(new Dictionary<string, object> { { Keys.Browser.GodModeWindowOpacity, 0 } }, settingsZero);
			sut.Map(new Dictionary<string, object> { { Keys.Browser.GodModeWindowOpacity, 101 } }, settingsOver);
			sut.Map(new Dictionary<string, object> { { Keys.Browser.GodModeWindowOpacity, "-10" } }, settingsNegative);

			Assert.AreEqual(30, settingsZero.Browser.GodModeWindowOpacity);
			Assert.AreEqual(30, settingsOver.Browser.GodModeWindowOpacity);
			Assert.AreEqual(30, settingsNegative.Browser.GodModeWindowOpacity);
		}
	}
}
