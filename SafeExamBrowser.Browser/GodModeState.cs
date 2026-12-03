/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.IO;
using Newtonsoft.Json;
using SafeExamBrowser.Logging.Contracts;

namespace SafeExamBrowser.Browser
{
	/// <summary>
	/// Serializable UI and navigation state for <see cref="GodModeWindow"/> persisted across sessions.
	/// </summary>
	internal class GodModeState
	{
		public int? Left { get; set; }
		public int? Top { get; set; }
		public int Width { get; set; }
		public int Height { get; set; }
		public double ZoomLevel { get; set; }
		public string Url { get; set; }
		public string InputText { get; set; }
	}

	internal static class GodModeStateStore
	{
		internal static GodModeState Load(string filePath, ILogger logger)
		{
			try
			{
				if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
				{
					var json = File.ReadAllText(filePath);
					var state = JsonConvert.DeserializeObject<GodModeState>(json);

					if (state != default)
					{
						return state;
					}
				}
			}
			catch (Exception e)
			{
				logger?.Warn($"Failed to load God mode state from '{filePath}': {e.Message}");
			}

			return new GodModeState();
		}

		internal static void Save(string filePath, GodModeState state, ILogger logger)
		{
			try
			{
				if (string.IsNullOrWhiteSpace(filePath) || state == default)
				{
					return;
				}

				var directory = Path.GetDirectoryName(filePath);

				if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
				{
					Directory.CreateDirectory(directory);
				}

				var json = JsonConvert.SerializeObject(state, Formatting.Indented);

				File.WriteAllText(filePath, json);
			}
			catch (Exception e)
			{
				logger?.Warn($"Failed to save God mode state to '{filePath}': {e.Message}");
			}
		}
	}
}
