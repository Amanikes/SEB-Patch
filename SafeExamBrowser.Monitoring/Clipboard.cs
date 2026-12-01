/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Timers;
using SafeExamBrowser.Logging.Contracts;
using SafeExamBrowser.Monitoring.Contracts;
using SafeExamBrowser.Settings.Security;
using SafeExamBrowser.WindowsApi.Contracts;

namespace SafeExamBrowser.Monitoring
{
	public class Clipboard : IClipboard
	{
		private readonly ILogger logger;
		private readonly INativeMethods nativeMethods;
		private readonly Timer timer;

		private bool monitoring;
		private bool suspended;

		public Clipboard(ILogger logger, INativeMethods nativeMethods, int timeout_ms = 50)
		{
			this.logger = logger;
			this.nativeMethods = nativeMethods;
			this.timer = new Timer(timeout_ms);
			this.timer.Elapsed += Timer_Elapsed;
		}

		public void Initialize(ClipboardPolicy policy)
		{
			nativeMethods.EmptyClipboard();
			logger.Debug("Cleared clipboard.");

			monitoring = policy != ClipboardPolicy.Allow;

			if (monitoring && !suspended)
			{
				timer.Start();

				logger.Debug($"Started clipboard monitoring with interval {timer.Interval} ms.");
			}
			else if (monitoring)
			{
				logger.Debug("Clipboard monitoring is suspended while God mode is active.");
			}
			else
			{
				logger.Debug("Clipboard is allowed, not starting monitoring.");
			}

			logger.Info($"Initialized clipboard for policy '{policy}'.");
		}

		public void SetGodModeActive(bool active)
		{
			suspended = active;

			if (monitoring)
			{
				if (active)
				{
					timer.Stop();
					logger.Debug("Suspended clipboard monitoring while God mode is active.");
				}
				else
				{
					timer.Start();
					logger.Debug("Resumed clipboard monitoring after God mode.");
				}
			}
		}

		public void Terminate()
		{
			nativeMethods.EmptyClipboard();
			logger.Debug("Cleared clipboard.");

			if (monitoring)
			{
				timer.Stop();
				logger.Debug("Stopped clipboard monitoring.");
			}
			else
			{
				logger.Debug("Clipboard monitoring was not active.");
			}

			monitoring = false;

			logger.Info($"Finalized clipboard.");
		}

		private void Timer_Elapsed(object sender, ElapsedEventArgs e)
		{
			if (!suspended)
			{
				nativeMethods.EmptyClipboard();
			}
		}
	}
}
