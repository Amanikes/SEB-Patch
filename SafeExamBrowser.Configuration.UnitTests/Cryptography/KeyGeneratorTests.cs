/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SafeExamBrowser.Configuration.Contracts;
using SafeExamBrowser.Configuration.Contracts.Integrity;
using SafeExamBrowser.Configuration.Cryptography;
using SafeExamBrowser.Logging.Contracts;

namespace SafeExamBrowser.Configuration.UnitTests.Cryptography
{
	[TestClass]
	public class KeyGeneratorTests
	{
		private AppConfig appConfig;
		private Mock<IIntegrityModule> integrityModule;
		private Mock<ILogger> logger;
		private KeyGenerator sut;

		[TestInitialize]
		public void Initialize()
		{
			appConfig = new AppConfig();
			integrityModule = new Mock<IIntegrityModule>();
			logger = new Mock<ILogger>();

			sut = new KeyGenerator(appConfig, integrityModule.Object, logger.Object);
		}

		[TestMethod]
		public void CalculateBrowserExamKeyHash_MustFailWithoutUrl()
		{
			Assert.Throws<Exception>(() => sut.CalculateBrowserExamKeyHash(default, default, default));
		}

		[TestMethod]
		public void CalculateConfigurationKeyHash_MustFailWithoutUrl()
		{
			Assert.Throws<Exception>(() => sut.CalculateConfigurationKeyHash(default, default));
		}

		[TestMethod]
		public void MustAllowForConcurrentKeyHashCalculation()
		{
			Parallel.For(0, 1000, (_) =>
			{
				sut.CalculateBrowserExamKeyHash(default, default, "https://www.safeexambrowser.org");
				sut.CalculateConfigurationKeyHash(default, "https://www.safeexambrowser.org");
			});
		}

		[TestMethod]
		public void CalculateBrowserExamKeyHash_MustUseConfiguredOfficialIdentityForFallback()
		{
			appConfig.CodeSignatureHash = "ECAC9DF025F5D208F6190FC4D6F9D329576598C7";
			appConfig.ProgramBuildVersion = "3.10.3.960";

			var configurationKey = "f8220afdb73ee5d5029bf0f6ea2f2e045bb446ce7673cc65d2e4453546e1349c";
			var requestHash = sut.CalculateBrowserExamKeyHash(configurationKey, default, "https://www.safeexambrowser.org");

			Assert.AreEqual("6f061429364dd531fc7554a5dd926c512ef78121d0ef0cf3e8db3064e9230e3a", requestHash);
		}

		[TestMethod]
		public void CalculateBrowserExamKeyHash_MustUseConfiguredBuildVersionForFallback()
		{
			appConfig.CodeSignatureHash = "ECAC9DF025F5D208F6190FC4D6F9D329576598C7";
			appConfig.ProgramBuildVersion = "9.9.9.999";

			var configurationKey = "f8220afdb73ee5d5029bf0f6ea2f2e045bb446ce7673cc65d2e4453546e1349c";
			var requestHash = sut.CalculateBrowserExamKeyHash(configurationKey, default, "https://www.safeexambrowser.org");

			Assert.AreEqual("5d8c3bd531e0c0d673496d288771e310cfc6a4234f71f39ce26691f328f22741", requestHash);
		}
	}
}
