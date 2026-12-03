/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Drawing;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace SafeExamBrowser.Browser.UnitTests
{
	[TestClass]
	public class GodModeWindowTests
	{
		[TestMethod]
		public void MustUseConfiguredDimensionsWhenPositive()
		{
			var size = GodModeWindow.ResolveSize(450, 320);

			Assert.AreEqual(new Size(450, 320), size);
		}

		[TestMethod]
		public void MustFallbackToDefaultSizeWhenDimensionsAreNotPositive()
		{
			var size = GodModeWindow.ResolveSize(0, -50);

			Assert.AreEqual(new Size(200, 200), size);
		}

		[TestMethod]
		public void MustResolveOpacityWithinBoundsOrFallback()
		{
			Assert.AreEqual(0.3, GodModeWindow.ResolveOpacity(30));
			Assert.AreEqual(0.75, GodModeWindow.ResolveOpacity(75));
			Assert.AreEqual(1.0, GodModeWindow.ResolveOpacity(100));
			Assert.AreEqual(1.0, GodModeWindow.ResolveOpacity(150));
			Assert.AreEqual(0.3, GodModeWindow.ResolveOpacity(0));
			Assert.AreEqual(0.3, GodModeWindow.ResolveOpacity(-5));
		}

		[TestMethod]
		public void MustUseAbsoluteHttpUrl()
		{
			Assert.AreEqual("https://example.com/path?q=1", GodModeWindow.ResolveUrl("https://example.com/path?q=1"));
			Assert.AreEqual("http://example.com/", GodModeWindow.ResolveUrl("http://example.com"));
		}

		[TestMethod]
		public void MustAddSchemeForUrlLikeInput()
		{
			Assert.AreEqual("https://example.com/", GodModeWindow.ResolveUrl("example.com"));
			Assert.AreEqual("https://www.example.com/path", GodModeWindow.ResolveUrl("www.example.com/path"));
			Assert.AreEqual("https://localhost:5000/", GodModeWindow.ResolveUrl("localhost:5000"));
			Assert.AreEqual("https://192.168.0.1:8080/", GodModeWindow.ResolveUrl("192.168.0.1:8080"));
		}

		[TestMethod]
		public void MustSearchWebForInputWhichIsNotUrl()
		{
			Assert.AreEqual("https://www.google.com/search?q=seb%20god%20mode", GodModeWindow.ResolveUrl("seb god mode"));
			Assert.AreEqual("https://www.google.com/search?q=hello", GodModeWindow.ResolveUrl("hello"));
			Assert.AreEqual("https://www.google.com/search?q=ftp%3A%2F%2Fexample.com", GodModeWindow.ResolveUrl("ftp://example.com"));
		}

		[TestMethod]
		public void MustCalculateZoomPercentageCorrectly()
		{
			Assert.AreEqual(100, GodModeWindow.CalculateZoomPercentage(0));
			Assert.AreEqual(105, GodModeWindow.CalculateZoomPercentage(0.2));
			Assert.AreEqual(25, GodModeWindow.CalculateZoomPercentage(-3.0));
			Assert.AreEqual(300, GodModeWindow.CalculateZoomPercentage(8.0));
		}

		[TestMethod]
		public void MustZoomInAndClampAtMaximum()
		{
			var level = GodModeWindow.ResolveZoomIn(0);

			Assert.AreEqual(0.2, level);
			Assert.AreEqual(8.0, GodModeWindow.ResolveZoomIn(8.0));
		}

		[TestMethod]
		public void MustZoomOutAndClampAtMinimum()
		{
			var level = GodModeWindow.ResolveZoomOut(0);

			Assert.AreEqual(-0.2, level);
			Assert.AreEqual(-3.0, GodModeWindow.ResolveZoomOut(-3.0));
		}

		[TestMethod]
		public void MustRestoreAndClampBoundsAcrossSessions()
		{
			var screen = new Rectangle(0, 0, 1920, 1080);
			var saved = new GodModeState { Left = 1700, Top = 900, Width = 500, Height = 400 };
			var (size, location) = GodModeWindow.ResolveBounds(saved, 200, 200, screen);

			Assert.AreEqual(new Size(500, 400), size);
			Assert.AreEqual(new Point(1420, 680), location);
		}

		[TestMethod]
		public void MustResolveInitialUrlAndZoomSafely()
		{
			Assert.AreEqual("https://example.com/search", GodModeWindow.ResolveInitialUrl("https://example.com/search"));
			Assert.AreEqual("about:blank", GodModeWindow.ResolveInitialUrl("not a url"));
			Assert.AreEqual("about:blank", GodModeWindow.ResolveInitialUrl(null));
			Assert.AreEqual(0.4, GodModeWindow.ResolveInitialZoom(0.4));
			Assert.AreEqual(8.0, GodModeWindow.ResolveInitialZoom(99));
			Assert.AreEqual(-3.0, GodModeWindow.ResolveInitialZoom(-99));
		}

		[TestMethod]
		public void MustPersistAndReloadGodModeState()
		{
			var tempFile = Path.Combine(Path.GetTempPath(), $"seb-godmode-test-{Guid.NewGuid():N}.json");

			try
			{
				var expected = new GodModeState
				{
					Left = 120,
					Top = 240,
					Width = 640,
					Height = 480,
					ZoomLevel = 0.6,
					Url = "https://www.google.com/search?q=hello",
					InputText = "hello"
				};

				GodModeStateStore.Save(tempFile, expected, null);
				var actual = GodModeStateStore.Load(tempFile, null);

				Assert.AreEqual(expected.Left, actual.Left);
				Assert.AreEqual(expected.Top, actual.Top);
				Assert.AreEqual(expected.Width, actual.Width);
				Assert.AreEqual(expected.Height, actual.Height);
				Assert.AreEqual(expected.ZoomLevel, actual.ZoomLevel);
				Assert.AreEqual(expected.Url, actual.Url);
				Assert.AreEqual(expected.InputText, actual.InputText);
			}
			finally
			{
				if (File.Exists(tempFile))
				{
					File.Delete(tempFile);
				}
			}
		}
	}
}
