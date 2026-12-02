/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using SafeExamBrowser.Logging.Contracts;
using SafeExamBrowser.UserInterface.Contracts;
using SafeExamBrowser.UserInterface.Shared.Utilities;

namespace SafeExamBrowser.UserInterface.Shared
{
	public class WindowGuard : IWindowGuard
	{
		private readonly ConcurrentStack<Window> cache;
		private readonly List<WeakReference<Window>> guarded;
		private readonly ILogger logger;

		private bool? active;
		private bool godModeActive;

		public WindowGuard(ILogger logger)
		{
			this.cache = new ConcurrentStack<Window>();
			this.guarded = new List<WeakReference<Window>>();
			this.logger = logger;
		}

		public void Activate()
		{
			active = true;

			while (cache.Any())
			{
				if (cache.TryPop(out var window))
				{
					Guard(window);
				}
			}
		}

		public void Deactivate()
		{
			active = false;
			cache.Clear();

			lock (guarded)
			{
				guarded.Clear();
			}
		}

		public void Register(object @object)
		{
			if (@object is Window window)
			{
				window.ExecuteWithAccess(() => window.Loaded += (o, a) => Triage(window));
			}
			else
			{
				throw new ArgumentException($"The given object '{@object}' is not an application window!", nameof(@object));
			}
		}

		public void SetGodModeActive(bool active)
		{
			godModeActive = active;

			if (this.active == true)
			{
				foreach (var window in SnapshotGuardedWindows())
				{
					if (active)
					{
						Unguard(window);
					}
					else
					{
						Guard(window);
					}
				}
			}
		}

		private void Guard(Window window)
		{
			TrackWindow(window);

			if (godModeActive)
			{
				return;
			}

			window.ExecuteWithAccess(() =>
			{
				var info = $"{window.GetType().Name}";

				try
				{
					var success = window.ExcludeFromCapture();

					if (success)
					{
						logger.Debug($"Successfully guarded window '{info}'.");
					}
					else
					{
						logger.Warn($"Failed to guard window '{info}'!");
					}
				}
				catch (Exception e)
				{
					logger.Error($"Failed to guard window '{info}'!", e);
				}
			});
		}

		private void Unguard(Window window)
		{
			window.ExecuteWithAccess(() =>
			{
				var info = $"{window.GetType().Name}";

				try
				{
					if (window.AllowCapture())
					{
						logger.Debug($"Temporarily allowed capture for window '{info}' while God mode is active.");
					}
				}
				catch (Exception e)
				{
					logger.Error($"Failed to allow capture for window '{info}'!", e);
				}
			});
		}

		private List<Window> SnapshotGuardedWindows()
		{
			var windows = new List<Window>();

			lock (guarded)
			{
				for (var i = guarded.Count - 1; i >= 0; i--)
				{
					if (guarded[i].TryGetTarget(out var window))
					{
						windows.Add(window);
					}
					else
					{
						guarded.RemoveAt(i);
					}
				}
			}

			return windows;
		}

		private void TrackWindow(Window window)
		{
			lock (guarded)
			{
				for (var i = guarded.Count - 1; i >= 0; i--)
				{
					if (!guarded[i].TryGetTarget(out var existing))
					{
						guarded.RemoveAt(i);
					}
					else if (ReferenceEquals(existing, window))
					{
						return;
					}
				}

				guarded.Add(new WeakReference<Window>(window));
			}
		}

		private void Triage(Window window)
		{
			if (active == true)
			{
				Guard(window);
			}
			else if (!active.HasValue)
			{
				cache.Push(window);
			}
		}
	}
}
