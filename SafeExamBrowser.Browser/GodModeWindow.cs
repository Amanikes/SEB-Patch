/*
 * Copyright (c) 2025 ETH Zürich, IT Services
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using CefSharp;
using CefSharp.WinForms;
using SafeExamBrowser.Browser.Handlers;
using SafeExamBrowser.Logging.Contracts;
using Timer = System.Windows.Forms.Timer;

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
		private const int MAX_ZOOM_PERCENTAGE = 300;
		private const int MIN_ZOOM_PERCENTAGE = 25;
		private const double ZOOM_FACTOR = 0.2;

		private static readonly Regex UrlPattern = new Regex(
			@"^(?:[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z]{2,63}(?::[0-9]{1,5})?(?:[/?#].*)?$",
			RegexOptions.Compiled);

		private readonly ChromiumWebBrowser browser;
		private readonly TextBox input;
		private readonly KeyboardHandler keyboardHandler;
		private readonly ILogger logger;
		private readonly Timer opacityTimer;
		private readonly Button screenshotButton;
		private readonly Timer screenshotFeedbackTimer;
		private readonly ToolTip toolTip;
		private readonly Button zoomInButton;
		private readonly Button zoomOutButton;
		private readonly Button zoomResetButton;

		private bool isCapturingScreenshot;
		private double zoomLevel;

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

			input = new TextBox { Dock = DockStyle.Fill };
			input.KeyDown += Input_KeyDown;

			screenshotButton = CreateToolbarButton("Snip", 36);
			screenshotButton.Click += (o, e) => TakeScreenshot();

			zoomInButton = CreateToolbarButton("+", 24);
			zoomInButton.Click += (o, e) => ZoomIn();

			zoomResetButton = CreateToolbarButton("100%", 40);
			zoomResetButton.Click += (o, e) => ZoomReset();

			zoomOutButton = CreateToolbarButton("-", 24);
			zoomOutButton.Click += (o, e) => ZoomOut();

			toolTip = new ToolTip();
			toolTip.SetToolTip(screenshotButton, "Take Screenshot & Copy (Ctrl+Shift+S)");
			toolTip.SetToolTip(zoomInButton, "Zoom In (Ctrl++)");
			toolTip.SetToolTip(zoomResetButton, "Reset Zoom (Ctrl+0)");
			toolTip.SetToolTip(zoomOutButton, "Zoom Out (Ctrl+-)");

			var topPanel = new Panel { Dock = DockStyle.Top, Height = input.PreferredHeight };
			topPanel.Controls.Add(input);
			topPanel.Controls.Add(zoomOutButton);
			topPanel.Controls.Add(zoomResetButton);
			topPanel.Controls.Add(zoomInButton);
			topPanel.Controls.Add(screenshotButton);

			keyboardHandler = new KeyboardHandler();
			keyboardHandler.ScreenshotRequested += () => InvokeOnUiThread(TakeScreenshot);
			keyboardHandler.ZoomInRequested += () => InvokeOnUiThread(ZoomIn);
			keyboardHandler.ZoomOutRequested += () => InvokeOnUiThread(ZoomOut);
			keyboardHandler.ZoomResetRequested += () => InvokeOnUiThread(ZoomReset);

			browser = new ChromiumWebBrowser("about:blank")
			{
				Dock = DockStyle.Fill,
				KeyboardHandler = keyboardHandler
			};
			browser.FrameLoadEnd += Browser_FrameLoadEnd;

			opacityTimer = new Timer { Interval = 100 };
			opacityTimer.Tick += OpacityTimer_Tick;

			screenshotFeedbackTimer = new Timer { Interval = 1200 };
			screenshotFeedbackTimer.Tick += (o, e) =>
			{
				screenshotFeedbackTimer.Stop();
				screenshotButton.Text = "Snip";
			};

			Controls.Add(browser);
			Controls.Add(topPanel);

			UpdateZoomUi();
		}

		internal static double CalculateZoomPercentage(double level)
		{
			return Math.Round((level * 25.0) + 100.0);
		}

		internal static Size ResolveSize(int width, int height)
		{
			return new Size(
				width > 0 ? width : DEFAULT_WINDOW_SIZE,
				height > 0 ? height : DEFAULT_WINDOW_SIZE);
		}

		internal static double ResolveZoomIn(double currentLevel)
		{
			return CalculateZoomPercentage(currentLevel) < MAX_ZOOM_PERCENTAGE
				? Math.Round(currentLevel + ZOOM_FACTOR, 2)
				: currentLevel;
		}

		internal static double ResolveZoomOut(double currentLevel)
		{
			return CalculateZoomPercentage(currentLevel) > MIN_ZOOM_PERCENTAGE
				? Math.Round(currentLevel - ZOOM_FACTOR, 2)
				: currentLevel;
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
			screenshotFeedbackTimer.Stop();
			screenshotFeedbackTimer.Dispose();
			toolTip.Dispose();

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

			if (!browser.ContainsFocus && TryHandleShortcut(keyData))
			{
				return true;
			}

			return base.ProcessCmdKey(ref msg, keyData);
		}

		private static Button CreateToolbarButton(string text, int width)
		{
			return new Button
			{
				Dock = DockStyle.Right,
				FlatStyle = FlatStyle.Flat,
				TabStop = false,
				Text = text,
				Width = width
			};
		}

		private bool TryHandleShortcut(Keys keyData)
		{
			switch (keyData)
			{
				case Keys.Control | Keys.Shift | Keys.S:
					TakeScreenshot();
					return true;
				case Keys.Control | Keys.Add:
				case Keys.Control | Keys.Oemplus:
				case Keys.Control | Keys.Shift | Keys.Oemplus:
				case Keys.Control | Keys.Shift | Keys.D1:
					ZoomIn();
					return true;
				case Keys.Control | Keys.Subtract:
				case Keys.Control | Keys.OemMinus:
					ZoomOut();
					return true;
				case Keys.Control | Keys.D0:
				case Keys.Control | Keys.NumPad0:
					ZoomReset();
					return true;
				default:
					return false;
			}
		}

		private void Browser_FrameLoadEnd(object sender, FrameLoadEndEventArgs e)
		{
			if (e.Frame.IsMain)
			{
				InvokeOnUiThread(() =>
				{
					if (zoomLevel != 0)
					{
						ApplyZoom();
					}
				});
			}
		}

		private void InvokeOnUiThread(Action action)
		{
			if (IsDisposed)
			{
				return;
			}

			if (InvokeRequired)
			{
				BeginInvoke(action);
			}
			else
			{
				action();
			}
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

		private void ZoomIn()
		{
			var nextLevel = ResolveZoomIn(zoomLevel);

			if (nextLevel != zoomLevel)
			{
				zoomLevel = nextLevel;
				ApplyZoom();
				UpdateZoomUi();
				logger.Debug($"Increased God mode page zoom to {CalculateZoomPercentage(zoomLevel)}%.");
			}
		}

		private void ZoomOut()
		{
			var nextLevel = ResolveZoomOut(zoomLevel);

			if (nextLevel != zoomLevel)
			{
				zoomLevel = nextLevel;
				ApplyZoom();
				UpdateZoomUi();
				logger.Debug($"Decreased God mode page zoom to {CalculateZoomPercentage(zoomLevel)}%.");
			}
		}

		private void ZoomReset()
		{
			zoomLevel = 0;
			ApplyZoom();
			UpdateZoomUi();
			logger.Debug($"Reset God mode page zoom to {CalculateZoomPercentage(zoomLevel)}%.");
		}

		private void ApplyZoom()
		{
			if (browser.IsBrowserInitialized && !browser.IsDisposed)
			{
				browser.SetZoomLevel(zoomLevel);
			}
		}

		private void UpdateZoomUi()
		{
			var percentage = CalculateZoomPercentage(zoomLevel);

			zoomResetButton.Text = $"{percentage}%";
			zoomInButton.Enabled = percentage < MAX_ZOOM_PERCENTAGE;
			zoomOutButton.Enabled = percentage > MIN_ZOOM_PERCENTAGE;
		}

		private void TakeScreenshot()
		{
			if (isCapturingScreenshot || IsDisposed)
			{
				return;
			}

			isCapturingScreenshot = true;
			opacityTimer.Stop();

			try
			{
				Visible = false;
				Application.DoEvents();
				Thread.Sleep(150);

				var bounds = SystemInformation.VirtualScreen;

				using (var screenCapture = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb))
				{
					using (var graphics = Graphics.FromImage(screenCapture))
					{
						graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
					}

					using (var overlay = new ScreenshotOverlayForm(screenCapture, bounds))
					{
						if (overlay.ShowDialog() == DialogResult.OK && overlay.SelectedRegion.Width > 0 && overlay.SelectedRegion.Height > 0)
						{
							using (var cropped = screenCapture.Clone(overlay.SelectedRegion, screenCapture.PixelFormat))
							{
								System.Windows.Forms.Clipboard.SetImage(cropped);
							}

							logger.Info($"Captured screenshot ({overlay.SelectedRegion.Width}x{overlay.SelectedRegion.Height}) to clipboard.");
							ShowScreenshotCopiedFeedback();
						}
					}
				}
			}
			catch (Exception e)
			{
				logger.Error("Failed to capture screenshot!", e);
			}
			finally
			{
				if (!IsDisposed)
				{
					Visible = true;
					opacityTimer.Start();
					Activate();
				}

				isCapturingScreenshot = false;
			}
		}

		private void ShowScreenshotCopiedFeedback()
		{
			screenshotFeedbackTimer.Stop();
			screenshotButton.Text = "OK";
			screenshotFeedbackTimer.Start();
		}
	}
}
