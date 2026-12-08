/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.IO;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SafeExamBrowser.Configuration.Contracts;
using SafeExamBrowser.Configuration.Cryptography;
using SafeExamBrowser.Configuration.DataCompression;
using SafeExamBrowser.Configuration.DataFormats;
using SafeExamBrowser.Configuration.DataResources;
using SafeExamBrowser.Configuration.Integrity;
using SafeExamBrowser.Logging.Contracts;

namespace SafeExamBrowser.Configuration.UnitTests
{
	[TestClass]
	public class RouteAIntegrationTests
	{
		private const string CONFIGURATION =
			"<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
			"<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">" +
			"<plist version=\"1.0\"><dict>" +
			"<key>startURL</key><string>https://example.com/exam</string>" +
			"<key>sendBrowserExamKey</key><true/>" +
			"<key>browserWindowWebView</key><integer>3</integer>" +
			"</dict></plist>";

		[TestMethod]
		public void PatchedPipeline_MustProduceOfficialConfigurationAndBrowserExamKeys()
		{
			SetEntryAssembly();

			var file = Path.GetTempFileName();

			try
			{
				File.WriteAllText(file, CONFIGURATION);

				var logger = new Mock<ILogger>().Object;
				var moduleLogger = new Mock<IModuleLogger>();
				moduleLogger.Setup(l => l.CloneFor(It.IsAny<string>())).Returns(moduleLogger.Object);

				var repository = new ConfigurationRepository(default, moduleLogger.Object);

				repository.Register(new XmlParser(new GZipCompressor(logger), logger));
				repository.Register(new FileResourceLoader(logger));

				var status = repository.TryLoadSettings(new Uri(file), out var settings);
				var appConfig = repository.InitializeAppConfig();
				var integrityModule = new IntegrityModule(appConfig, logger);
				var keyGenerator = new KeyGenerator(appConfig, integrityModule, logger);
				var configurationKey = settings.Browser.ConfigurationKey;

				Assert.AreEqual(LoadStatus.Success, status);
				Assert.AreEqual("ECAC9DF025F5D208F6190FC4D6F9D329576598C7", appConfig.CodeSignatureHash);
				Assert.AreEqual("3.10.3.960", appConfig.ProgramBuildVersion);
				Assert.AreEqual("5d0b0346562c9f5e22a1e0c2453333366bb075fe1b272045921ae90d07145a4a", configurationKey);
				Assert.IsFalse(integrityModule.TryCalculateBrowserExamKey(configurationKey, string.Empty, out _));
				Assert.AreEqual("9650569bea9fbef2bc6e87daacfcf78b5ec6cf38494874542ae8668726459946", CalculateBrowserExamKey(appConfig, configurationKey, settings.Browser.BrowserExamKeySalt));
				Assert.AreEqual("7b880ef4d1be29ca0b9f54e282863a0b79bc593359625213d0cdf38f1b27b30a", keyGenerator.CalculateBrowserExamKeyHash(configurationKey, settings.Browser.BrowserExamKeySalt, settings.Browser.StartUrl));
				Assert.AreEqual("70d0d24801b6fc352e7d78c76d3b7d0cb88a79de96d230d7b7c928fa4e38c2ac", keyGenerator.CalculateConfigurationKeyHash(configurationKey, settings.Browser.StartUrl));
			}
			finally
			{
				File.Delete(file);
			}
		}

		private string CalculateBrowserExamKey(AppConfig appConfig, string configurationKey, byte[] salt)
		{
			using (var algorithm = new System.Security.Cryptography.HMACSHA256(salt ?? new byte[0]))
			{
				var message = System.Text.Encoding.UTF8.GetBytes(appConfig.CodeSignatureHash + appConfig.ProgramBuildVersion + configurationKey);
				var hash = algorithm.ComputeHash(message);

				return BitConverter.ToString(hash).ToLowerInvariant().Replace("-", string.Empty);
			}
		}

		private void SetEntryAssembly()
		{
			var assembly = Assembly.GetCallingAssembly();
			var manager = new AppDomainManager();
			var entryAssemblyField = manager.GetType().GetField("m_entryAssembly", BindingFlags.Instance | BindingFlags.NonPublic);

			entryAssemblyField.SetValue(manager, assembly);

			var domain = AppDomain.CurrentDomain;
			var domainManagerField = domain.GetType().GetField("_domainManager", BindingFlags.Instance | BindingFlags.NonPublic);

			domainManagerField.SetValue(domain, manager);
		}
	}
}
