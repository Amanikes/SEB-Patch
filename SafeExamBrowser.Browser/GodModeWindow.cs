/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Drawing;
using System.Net;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CefSharp.WinForms;
using SafeExamBrowser.Logging.Contracts;

namespace SafeExamBrowser.Browser
{
	/// <summary>
	/// A small browser window which allows to search the web or open any URL independently of the configured start page.
	/// </summary>
	internal class GodModeWindow : Form
	{
		private const int DEFAULT_WINDOW_SIZE = 200;
		private const double INACTIVE_OPACITY = 0.3;
		private const string GOOGLE_SEARCH_URL = "https://www.google.com/search?q=";

		private static readonly Regex UrlPattern = new Regex(
			@"^(?:[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z]{2,63}(?::[0-9]{1,5})?(?:[/?#].*)?$",
			RegexOptions.Compiled);

		private readonly ChromiumWebBrowser browser;
		private readonly TextBox input;
		private readonly ILogger logger;
		private readonly Timer opacityTimer;

		internal GodModeWindow(ILogger logger, int width = DEFAULT_WINDOW_SIZE, int height = DEFAULT_WINDOW_SIZE)
		{
			this.logger = logger;

			Size = ResolveSize(width, height);
			FormBorderStyle = FormBorderStyle.SizableToolWindow;
			MaximizeBox = false;
			MinimizeBox = false;
			ShowInTaskbar = false;
			StartPosition = FormStartPosition.CenterScreen;
			Text = "God Mode";
			TopMost = true;
			Opacity = INACTIVE_OPACITY;

			input = new TextBox { Dock = DockStyle.Top };
			input.KeyDown += Input_KeyDown;

			browser = new ChromiumWebBrowser("about:blank") { Dock = DockStyle.Fill };

			opacityTimer = new Timer { Interval = 100 };
			opacityTimer.Tick += OpacityTimer_Tick;

			Controls.Add(browser);
			Controls.Add(input);
		}

		internal static Size ResolveSize(int width, int height)
		{
			return new Size(
				width > 0 ? width : DEFAULT_WINDOW_SIZE,
				height > 0 ? height : DEFAULT_WINDOW_SIZE);
		}

		internal static string ResolveUrl(string input)
		{
			var text = (input ?? string.Empty).Trim();

			if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
			{
				return uri.AbsoluteUri;
			}

			if (LooksLikeUrl(text) && Uri.TryCreate($"{Uri.UriSchemeHttps}://{text}", UriKind.Absolute, out uri))
			{
				return uri.AbsoluteUri;
			}

			return $"{GOOGLE_SEARCH_URL}{Uri.EscapeDataString(text)}";
		}

		private static bool LooksLikeUrl(string text)
		{
			if (string.IsNullOrWhiteSpace(text) || text.IndexOfAny(new[] { ' ', '\t', '\r', '\n' }) >= 0)
			{
				return false;
			}

			if (UrlPattern.IsMatch(text))
			{
				return true;
			}

			var authority = text.Split('/', '?', '#')[0];
			var host = authority.Split(':')[0];

			return authority.Equals("localhost", StringComparison.OrdinalIgnoreCase)
				|| authority.StartsWith("localhost:", StringComparison.OrdinalIgnoreCase)
				|| IPAddress.TryParse(host, out _);
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			opacityTimer.Stop();
			opacityTimer.Dispose();

			base.OnFormClosed(e);
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);

			opacityTimer.Start();
			Activate();
			input.Focus();
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (keyData == Keys.Escape)
			{
				Close();

				return true;
			}

			return base.ProcessCmdKey(ref msg, keyData);
		}

		private void OpacityTimer_Tick(object sender, EventArgs e)
		{
			var opacity = Bounds.Contains(Cursor.Position) ? 1.0 : INACTIVE_OPACITY;

			if (Opacity != opacity)
			{
				Opacity = opacity;
			}
		}

		private void Input_KeyDown(object sender, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Enter && !string.IsNullOrWhiteSpace(input.Text))
			{
				var url = ResolveUrl(input.Text);

				logger.Info($"Navigating to '{url}'...");
				browser.Load(url);

				e.Handled = true;
				e.SuppressKeyPress = true;
			}
		}
	}
}
