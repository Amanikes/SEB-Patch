/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SafeExamBrowser.Configuration.Contracts;
using SafeExamBrowser.Configuration.Integrity;
using SafeExamBrowser.Logging.Contracts;

namespace SafeExamBrowser.Configuration.UnitTests.Integrity
{
	[TestClass]
	public class IntegrityModuleTests
	{
		[TestMethod]
		public void TryCalculateBrowserExamKey_MustNotUseNativeModule()
		{
			var logger = new Mock<ILogger>();
			var sut = new IntegrityModule(new AppConfig(), logger.Object);

			var success = sut.TryCalculateBrowserExamKey("configurationKey", "salt", out var browserExamKey);

			Assert.IsFalse(success);
			Assert.IsNull(browserExamKey);
		}
	}
}
