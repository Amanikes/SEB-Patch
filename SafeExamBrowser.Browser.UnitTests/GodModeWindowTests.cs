/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Drawing;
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
		public void MustNormalizeScreenshotSelectionRegardlessOfDragDirection()
		{
			var bounds = new Size(1920, 1080);

			Assert.AreEqual(new Rectangle(100, 150, 200, 100), ScreenshotOverlayForm.NormalizeSelection(new Point(100, 150), new Point(300, 250), bounds));
			Assert.AreEqual(new Rectangle(100, 150, 200, 100), ScreenshotOverlayForm.NormalizeSelection(new Point(300, 250), new Point(100, 150), bounds));
		}

		[TestMethod]
		public void MustClampScreenshotSelectionToScreenBounds()
		{
			var bounds = new Size(800, 600);

			Assert.AreEqual(new Rectangle(0, 0, 800, 600), ScreenshotOverlayForm.NormalizeSelection(new Point(-50, -20), new Point(900, 700), bounds));
		}
	}
}
