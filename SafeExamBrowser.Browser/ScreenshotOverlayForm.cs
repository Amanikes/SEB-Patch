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

namespace SafeExamBrowser.Browser
{
	/// <summary>
	/// Full-screen snipping overlay allowing the user to select a region (or press Enter for full screen) to copy to the clipboard.
	/// </summary>
	internal class ScreenshotOverlayForm : Form
	{
		internal const int MIN_SELECTION_SIZE = 4;

		private readonly Bitmap screenCapture;

		private Point currentPoint;
		private bool isSelecting;
		private Point startPoint;

		internal Rectangle SelectedRegion { get; private set; }

		internal ScreenshotOverlayForm(Bitmap screenCapture, Rectangle virtualScreenBounds)
		{
			this.screenCapture = screenCapture;

			Bounds = virtualScreenBounds;
			Cursor = Cursors.Cross;
			DoubleBuffered = true;
			FormBorderStyle = FormBorderStyle.None;
			KeyPreview = true;
			ShowInTaskbar = false;
			StartPosition = FormStartPosition.Manual;
			TopMost = true;
		}

		internal static Rectangle NormalizeSelection(Point start, Point end, Size bounds)
		{
			var left = Math.Max(0, Math.Min(start.X, end.X));
			var top = Math.Max(0, Math.Min(start.Y, end.Y));
			var right = Math.Min(bounds.Width, Math.Max(start.X, end.X));
			var bottom = Math.Min(bounds.Height, Math.Max(start.Y, end.Y));

			return new Rectangle(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Escape)
			{
				DialogResult = DialogResult.Cancel;
				Close();
				return;
			}

			if (e.KeyCode == Keys.Enter)
			{
				SelectedRegion = new Rectangle(Point.Empty, screenCapture.Size);
				DialogResult = DialogResult.OK;
				Close();
				return;
			}

			base.OnKeyDown(e);
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Right)
			{
				DialogResult = DialogResult.Cancel;
				Close();
				return;
			}

			if (e.Button == MouseButtons.Left)
			{
				isSelecting = true;
				startPoint = e.Location;
				currentPoint = e.Location;
				Capture = true;
				Invalidate();
			}

			base.OnMouseDown(e);
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			if (isSelecting)
			{
				currentPoint = e.Location;
				Invalidate();
			}

			base.OnMouseMove(e);
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			if (isSelecting && e.Button == MouseButtons.Left)
			{
				isSelecting = false;
				Capture = false;

				var selection = NormalizeSelection(startPoint, e.Location, screenCapture.Size);

				if (selection.Width >= MIN_SELECTION_SIZE && selection.Height >= MIN_SELECTION_SIZE)
				{
					SelectedRegion = selection;
					DialogResult = DialogResult.OK;
					Close();
					return;
				}

				Invalidate();
			}

			base.OnMouseUp(e);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.DrawImage(screenCapture, 0, 0, ClientSize.Width, ClientSize.Height);

			using (var dimBrush = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
			{
				e.Graphics.FillRectangle(dimBrush, ClientRectangle);
			}

			if (isSelecting)
			{
				var selection = NormalizeSelection(startPoint, currentPoint, screenCapture.Size);

				if (selection.Width > 0 && selection.Height > 0)
				{
					DrawSelection(e.Graphics, selection);
				}
			}

			DrawHintBanner(e.Graphics);
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			Activate();
		}

		private void DrawHintBanner(Graphics graphics)
		{
			const string hint = "Drag to capture area  |  Enter: full screen  |  Esc / Right-click: cancel";
			var textSize = graphics.MeasureString(hint, Font);
			var paddingX = 12;
			var paddingY = 6;
			var bannerRect = new RectangleF(
				(ClientSize.Width - textSize.Width) / 2f - paddingX,
				14,
				textSize.Width + paddingX * 2,
				textSize.Height + paddingY * 2);

			using (var bgBrush = new SolidBrush(Color.FromArgb(190, 24, 24, 24)))
			using (var borderPen = new Pen(Color.FromArgb(140, 255, 255, 255), 1))
			{
				graphics.FillRectangle(bgBrush, bannerRect);
				graphics.DrawRectangle(borderPen, bannerRect.X, bannerRect.Y, bannerRect.Width, bannerRect.Height);
				graphics.DrawString(hint, Font, Brushes.White, bannerRect.X + paddingX, bannerRect.Y + paddingY);
			}
		}

		private void DrawSelection(Graphics graphics, Rectangle selection)
		{
			graphics.DrawImage(screenCapture, selection, selection, GraphicsUnit.Pixel);

			using (var borderPen = new Pen(Color.FromArgb(0, 120, 215), 2))
			{
				graphics.DrawRectangle(borderPen, selection.X, selection.Y, Math.Max(1, selection.Width - 1), Math.Max(1, selection.Height - 1));
			}

			var label = $"{selection.Width} x {selection.Height}";
			var labelSize = graphics.MeasureString(label, Font);
			var labelX = Math.Min(ClientSize.Width - labelSize.Width - 8, selection.X);
			var labelY = selection.Y >= labelSize.Height + 10 ? selection.Y - labelSize.Height - 6 : selection.Y + 6;
			var badgeRect = new RectangleF(Math.Max(4, labelX), labelY, labelSize.Width + 8, labelSize.Height + 4);

			using (var bgBrush = new SolidBrush(Color.FromArgb(200, 0, 120, 215)))
			{
				graphics.FillRectangle(bgBrush, badgeRect);
				graphics.DrawString(label, Font, Brushes.White, badgeRect.X + 4, badgeRect.Y + 2);
			}
		}
	}
}
