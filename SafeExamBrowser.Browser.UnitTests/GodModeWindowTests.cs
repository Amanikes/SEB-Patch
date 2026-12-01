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
	}
}
