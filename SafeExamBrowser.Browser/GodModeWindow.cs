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
		private const int DEFAULT_OPACITY_PERCENT = 30;
		private const int DEFAULT_WINDOW_SIZE = 200;
		private const double INACTIVE_OPACITY = 0.3;
		private const string GOOGLE_SEARCH_URL = "https://www.google.com/search?q=";
		private const int MAX_ZOOM_PERCENTAGE = 300;
		private const double MAX_ZOOM_LEVEL = 8.0;
		private const int MIN_ZOOM_PERCENTAGE = 25;
		private const double MIN_ZOOM_LEVEL = -3.0;
		private const double ZOOM_FACTOR = 0.2;

		private static readonly Regex UrlPattern = new Regex(
			@"^(?:[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z]{2,63}(?::[0-9]{1,5})?(?:[/?#].*)?$",
			RegexOptions.Compiled);

		private readonly ChromiumWebBrowser browser;
		private readonly double inactiveOpacity;
		private readonly TextBox input;
		private readonly KeyboardHandler keyboardHandler;
		private readonly ILogger logger;
		private readonly Timer opacityTimer;
		private readonly Action<GodModeState> saveState;
		private readonly Button screenshotButton;
		private readonly Timer screenshotFeedbackTimer;
		private readonly ToolTip toolTip;
		private readonly Button zoomInButton;
		private readonly Button zoomOutButton;
		private readonly Button zoomResetButton;

		private bool allowClose;
		private string currentUrl;
		private bool initializing = true;
		private bool isCapturingScreenshot;
		private double zoomLevel;

		internal event Action HiddenByUser;

		internal GodModeWindow(
			ILogger logger,
			int width = DEFAULT_WINDOW_SIZE,
			int height = DEFAULT_WINDOW_SIZE,
			int opacityPercent = DEFAULT_OPACITY_PERCENT,
			GodModeState savedState = default,
			Action<GodModeState> saveState = default,
			IRequestContext requestContext = default)
		{
			this.inactiveOpacity = ResolveOpacity(opacityPercent);
			this.logger = logger;
			this.saveState = saveState;

			var (resolvedSize, resolvedLocation) = ResolveBounds(savedState, width, height, SystemInformation.VirtualScreen);

			Size = resolvedSize;
			FormBorderStyle = FormBorderStyle.SizableToolWindow;
			MaximizeBox = false;
			MinimizeBox = false;
			ShowInTaskbar = false;
			Text = "God Mode";
			TopMost = true;
			Opacity = inactiveOpacity;

			if (resolvedLocation.HasValue)
			{
				StartPosition = FormStartPosition.Manual;
				Location = resolvedLocation.Value;
			}
			else
			{
				StartPosition = FormStartPosition.CenterScreen;
			}

			zoomLevel = ResolveInitialZoom(savedState?.ZoomLevel);
			currentUrl = ResolveInitialUrl(savedState?.Url);

			input = new TextBox
			{
				Dock = DockStyle.Fill,
				Text = savedState?.InputText ?? (currentUrl != "about:blank" ? currentUrl : string.Empty)
			};
			input.KeyDown += Input_KeyDown;

			screenshotButton = CreateToolbarButton("Shot", 38);
			screenshotButton.Click += (o, e) => TakeScreenshot();

			zoomInButton = CreateToolbarButton("+", 24);
			zoomInButton.Click += (o, e) => ZoomIn();

			zoomResetButton = CreateToolbarButton("100%", 40);
			zoomResetButton.Click += (o, e) => ZoomReset();

			zoomOutButton = CreateToolbarButton("-", 24);
			zoomOutButton.Click += (o, e) => ZoomOut();

			toolTip = new ToolTip();
			toolTip.SetToolTip(screenshotButton, "Take Full Screenshot & Copy (PrintScreen / Ctrl+Shift+S)");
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

			browser = requestContext != default
				? new ChromiumWebBrowser(currentUrl, requestContext)
				: new ChromiumWebBrowser(currentUrl);
			browser.Dock = DockStyle.Fill;
			browser.KeyboardHandler = keyboardHandler;
			browser.AddressChanged += Browser_AddressChanged;
			browser.FrameLoadEnd += Browser_FrameLoadEnd;
			browser.IsBrowserInitializedChanged += Browser_IsBrowserInitializedChanged;

			opacityTimer = new Timer { Interval = 100 };
			opacityTimer.Tick += OpacityTimer_Tick;

			screenshotFeedbackTimer = new Timer { Interval = 1200 };
			screenshotFeedbackTimer.Tick += (o, e) =>
			{
				screenshotFeedbackTimer.Stop();
				screenshotButton.Text = "Shot";
			};

			Controls.Add(browser);
			Controls.Add(topPanel);

			Move += (o, e) => PersistState();
			ResizeEnd += (o, e) => PersistState();

			UpdateZoomUi();
			initializing = false;
		}

		internal void ForceClose()
		{
			allowClose = true;
			PersistState();

			if (!IsDisposed)
			{
				Close();
			}
		}

		internal void HideFromUser()
		{
			PersistState();
			Hide();
		}

		internal static double CalculateZoomPercentage(double level)
		{
			return Math.Round((level * 25.0) + 100.0);
		}

		internal static (Size Size, Point? Location) ResolveBounds(GodModeState state, int defaultWidth, int defaultHeight, Rectangle virtualScreen)
		{
			var fallbackSize = ResolveSize(defaultWidth, defaultHeight);
			var width = state?.Width > 0 ? state.Width : fallbackSize.Width;
			var height = state?.Height > 0 ? state.Height : fallbackSize.Height;

			if (virtualScreen.Width > 0 && virtualScreen.Height > 0)
			{
				width = Math.Min(width, virtualScreen.Width);
				height = Math.Min(height, virtualScreen.Height);
			}

			var size = new Size(width, height);

			if (state?.Left.HasValue == true && state?.Top.HasValue == true && virtualScreen.Width > 0 && virtualScreen.Height > 0)
			{
				var maxLeft = Math.Max(virtualScreen.Left, virtualScreen.Right - width);
				var maxTop = Math.Max(virtualScreen.Top, virtualScreen.Bottom - height);
				var x = Math.Max(virtualScreen.Left, Math.Min(state.Left.Value, maxLeft));
				var y = Math.Max(virtualScreen.Top, Math.Min(state.Top.Value, maxTop));

				return (size, new Point(x, y));
			}

			return (size, default(Point?));
		}

		internal static string ResolveInitialUrl(string savedUrl)
		{
			var trimmed = (savedUrl ?? string.Empty).Trim();

			if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
			{
				return uri.AbsoluteUri;
			}

			return "about:blank";
		}

		internal static double ResolveInitialZoom(double? savedZoomLevel)
		{
			if (!savedZoomLevel.HasValue || double.IsNaN(savedZoomLevel.Value) || double.IsInfinity(savedZoomLevel.Value))
			{
				return 0;
			}

			var clamped = Math.Max(MIN_ZOOM_LEVEL, Math.Min(MAX_ZOOM_LEVEL, savedZoomLevel.Value));

			return Math.Round(clamped, 2);
		}

		internal static double ResolveOpacity(int opacityPercent)
		{
			if (opacityPercent <= 0)
			{
				return INACTIVE_OPACITY;
			}

			return Math.Min(100, opacityPercent) / 100.0;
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

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			PersistState();

			if (!allowClose && e.CloseReason == CloseReason.UserClosing)
			{
				e.Cancel = true;
				Hide();
				HiddenByUser?.Invoke();

				return;
			}

			base.OnFormClosing(e);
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

		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);

			if (Visible && !isCapturingScreenshot)
			{
				opacityTimer.Start();
				Activate();
				input.Focus();
			}
			else if (!Visible && !isCapturingScreenshot)
			{
				opacityTimer.Stop();
			}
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
				case Keys.PrintScreen:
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

		private void Browser_AddressChanged(object sender, AddressChangedEventArgs e)
		{
			InvokeOnUiThread(() =>
			{
				if (!string.IsNullOrWhiteSpace(e.Address))
				{
					currentUrl = e.Address;
					PersistState();
				}
			});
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

		private void Browser_IsBrowserInitializedChanged(object sender, EventArgs e)
		{
			InvokeOnUiThread(() =>
			{
				if (zoomLevel != 0)
				{
					ApplyZoom();
				}
			});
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
			var opacity = Bounds.Contains(Cursor.Position) ? 1.0 : inactiveOpacity;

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

				currentUrl = url;
				PersistState();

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
				PersistState();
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
				PersistState();
				logger.Debug($"Decreased God mode page zoom to {CalculateZoomPercentage(zoomLevel)}%.");
			}
		}

		private void ZoomReset()
		{
			zoomLevel = 0;
			ApplyZoom();
			UpdateZoomUi();
			PersistState();
			logger.Debug($"Reset God mode page zoom to {CalculateZoomPercentage(zoomLevel)}%.");
		}

		private void PersistState()
		{
			if (initializing || saveState == default || IsDisposed)
			{
				return;
			}

			var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;

			saveState(new GodModeState
			{
				Left = bounds.Left,
				Top = bounds.Top,
				Width = bounds.Width,
				Height = bounds.Height,
				ZoomLevel = zoomLevel,
				Url = currentUrl,
				InputText = input.Text
			});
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
				Thread.Sleep(120);

				var bounds = SystemInformation.VirtualScreen;

				using (var screenCapture = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb))
				{
					using (var graphics = Graphics.FromImage(screenCapture))
					{
						graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
					}

					var dataObject = new DataObject();
					dataObject.SetImage(screenCapture);
					System.Windows.Forms.Clipboard.SetDataObject(dataObject, true, 5, 50);
				}

				logger.Info($"Captured full screenshot ({bounds.Width}x{bounds.Height}) to clipboard.");
				ShowScreenshotCopiedFeedback();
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
