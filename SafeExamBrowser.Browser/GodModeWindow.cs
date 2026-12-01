/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Drawing;
using System.Windows.Forms;
using CefSharp.WinForms;
using SafeExamBrowser.Logging.Contracts;

namespace SafeExamBrowser.Browser
{
	/// <summary>
	/// A small browser window which allows to search the web independently of the configured start page.
	/// </summary>
	internal class GodModeWindow : Form
	{
		private const int DEFAULT_WINDOW_SIZE = 200;

		private readonly ChromiumWebBrowser browser;
		private readonly TextBox input;
		private readonly ILogger logger;

		internal GodModeWindow(ILogger logger, int width = DEFAULT_WINDOW_SIZE, int height = DEFAULT_WINDOW_SIZE)
		{
			this.logger = logger;

			Size = ResolveSize(width, height);
			FormBorderStyle = FormBorderStyle.FixedToolWindow;
			MaximizeBox = false;
			MinimizeBox = false;
			ShowInTaskbar = false;
			StartPosition = FormStartPosition.CenterScreen;
			Text = "God Mode";
			TopMost = true;

			input = new TextBox { Dock = DockStyle.Top };
			input.KeyDown += Input_KeyDown;

			browser = new ChromiumWebBrowser("about:blank") { Dock = DockStyle.Fill };

			Controls.Add(browser);
			Controls.Add(input);
		}

		internal static Size ResolveSize(int width, int height)
		{
			return new Size(
				width > 0 ? width : DEFAULT_WINDOW_SIZE,
				height > 0 ? height : DEFAULT_WINDOW_SIZE);
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);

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

		private void Input_KeyDown(object sender, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Enter && !string.IsNullOrWhiteSpace(input.Text))
			{
				var query = Uri.EscapeDataString(input.Text);
				var url = $"https://www.google.com/search?q={query}";

				logger.Info($"Searching the web for '{input.Text}'...");
				browser.Load(url);

				e.Handled = true;
				e.SuppressKeyPress = true;
			}
		}
	}
}
