using System.Drawing;
using System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

namespace Lensa;

internal static class TrayUi
{
    public static Icon CreateAppIcon()
    {
        // Render at 4x supersampled resolution, then downsample with HighQualityBicubic
        // to the exact native Windows tray icon size so Windows displays it 1:1 with zero jaggedness.
        var targetSize = Math.Max(Forms.SystemInformation.SmallIconSize.Width, 24);
        const int hiRes = 128;

        using var hiBmp = new Bitmap(hiRes, hiRes, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(hiBmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            // Full-bleed obsidian circular badge
            using var bgBrush = new SolidBrush(Color.FromArgb(0x09, 0x09, 0x0B));
            g.FillEllipse(bgBrush, 2f, 2f, 124f, 124f);

            // Crisp white lens-outline ring
            using var ringPen = new Pen(Color.White, 9.5f);
            g.DrawEllipse(ringPen, 7f, 7f, 114f, 114f);

            // Halftone lens-blur dot matrix scaled cleanly inside the ring
            const float scale = 4.2f;
            const float offset = 13.6f; // maps 24x24 center (12,12) -> (64,64)

            void DrawDot(float x, float y, float r, int alpha)
            {
                var cx = offset + x * scale;
                var cy = offset + y * scale;
                var rad = r * scale;
                using var b = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255));
                g.FillEllipse(b, cx - rad, cy - rad, rad * 2f, rad * 2f);
            }

            // 4 large center dots
            foreach (var (x, y) in new[] { (10f, 10f), (14f, 10f), (10f, 14f), (14f, 14f) })
                DrawDot(x, y, 1.5f, 255);

            // 12 medium ring dots
            foreach (var (x, y) in new[]
            {
                (6f, 6f), (6f, 10f), (6f, 14f), (6f, 18f),
                (10f, 6f), (14f, 6f), (10f, 18f), (14f, 18f),
                (18f, 6f), (18f, 10f), (18f, 14f), (18f, 18f)
            })
                DrawDot(x, y, 1.0f, 230);

            // 8 subtle outer dots
            foreach (var (x, y) in new[]
            {
                (3f, 10f), (3f, 14f), (21f, 10f), (21f, 14f),
                (10f, 3f), (14f, 3f), (10f, 21f), (14f, 21f)
            })
                DrawDot(x, y, 0.65f, 185);
        }

        using var nativeBmp = new Bitmap(targetSize, targetSize, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(nativeBmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            g.DrawImage(hiBmp, new Rectangle(0, 0, targetSize, targetSize));
        }

        var hIcon = nativeBmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    public static Forms.ContextMenuStrip BuildContextMenu(
        Action onToggleDrawing,
        Action onOpenFolder,
        Action<bool> onToggleStartup,
        bool isStartupEnabled,
        Action onExit)
    {
        var menu = new Forms.ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            ShowImageMargin = false,
            ShowCheckMargin = false,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            BackColor = Color.FromArgb(0x20, 0x20, 0x20),
            ForeColor = Color.White,
            DropShadowEnabled = true
        };

        menu.Opening += (_, _) =>
        {
            if (menu.Handle != IntPtr.Zero)
            {
                int pref = NativeMethods.DWMWCP_ROUND;
                NativeMethods.DwmSetWindowAttribute(menu.Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            }
        };

        var drawItem = new Forms.ToolStripMenuItem("Start Drawing")
        {
            ShortcutKeyDisplayString = "Alt+Shift+D",
            Padding = new Forms.Padding(0, 5, 0, 5)
        };
        drawItem.Margin = new Forms.Padding(0, 4, 0, 0);
        drawItem.Click += (_, _) => onToggleDrawing();
        menu.Items.Add(drawItem);


        var folderItem = new Forms.ToolStripMenuItem("Open Captures")
        {
            Padding = new Forms.Padding(0, 5, 0, 5)
        };
        folderItem.Click += (_, _) => onOpenFolder();
        menu.Items.Add(folderItem);

        var startupItem = new Forms.ToolStripMenuItem("Start with Windows")
        {
            ShortcutKeyDisplayString = isStartupEnabled ? "On" : "Off",
            Padding = new Forms.Padding(0, 5, 0, 5)
        };
        var startupEnabled = isStartupEnabled;
        startupItem.Click += (_, _) =>
        {
            startupEnabled = !startupEnabled;
            onToggleStartup(startupEnabled);
            startupItem.ShortcutKeyDisplayString = startupEnabled ? "On" : "Off";
        };
        menu.Items.Add(startupItem);


        var exitItem = new Forms.ToolStripMenuItem("Quit")
        {
            Padding = new Forms.Padding(0, 5, 0, 5)
        };
        exitItem.Margin = new Forms.Padding(0, 0, 0, 4);
        exitItem.Click += (_, _) => onExit();
        menu.Items.Add(exitItem);

        return menu;
    }

    private static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2f;
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private sealed class DarkMenuRenderer : Forms.ToolStripProfessionalRenderer
    {
        private static readonly Color BgColor = Color.FromArgb(0x20, 0x20, 0x20);
        private static readonly Color BorderColor = Color.FromArgb(0x3D, 0x3D, 0x3D);
        private static readonly Color HoverColor = Color.FromArgb(0x33, 0x33, 0x33);
        private static readonly Color SeparatorColor = Color.FromArgb(0x35, 0x35, 0x35);

        public DarkMenuRenderer() : base(new DarkColorTable()) { }

        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(BgColor);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(BorderColor, 1f);
            var rect = new Rectangle(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
            e.Graphics.DrawRectangle(pen, rect);
        }

        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled)
                return;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            // Hug the same text rectangle used by OnRenderItemText so the pill stays tight around the label and shortcut
            var text = GetTextRect(e.Item);
            var rect = new RectangleF(text.Left - 8f, 4f, text.Width + 16f, e.Item.Height - 6f);
            using var path = CreateRoundedRect(rect, 4f);
            using var brush = new SolidBrush(HoverColor);
            e.Graphics.FillPath(brush, path);
        }

        // Lay text out against the visible strip width so the label and shortcut get equal insets
        private static Rectangle GetTextRect(Forms.ToolStripItem item)
        {
            var area = item.Owner?.ClientRectangle ?? item.Bounds;
            return new Rectangle(area.Left - item.Bounds.Left + 16, 0, area.Width - 32, item.Height);
        }

        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
        {
            var isShortcut = e.Item is Forms.ToolStripMenuItem mi &&
                             !string.IsNullOrEmpty(mi.ShortcutKeyDisplayString) &&
                             e.Text == mi.ShortcutKeyDisplayString;

            e.TextColor = isShortcut
                ? Color.FromArgb(0x9E, 0x9E, 0x9E)
                : Color.White;

            e.TextRectangle = GetTextRect(e.Item);

            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
        {
            var y = e.Item.Height / 2;
            var offset = -e.Item.Bounds.Left;
            var width = e.ToolStrip?.ClientSize.Width ?? e.Item.Width;
            using var pen = new Pen(SeparatorColor, 1f);
            e.Graphics.DrawLine(pen, offset + 1, y, offset + width - 1, y);
        }
    }

    private sealed class DarkColorTable : Forms.ProfessionalColorTable
    {
        private static readonly Color Bg = Color.FromArgb(0x20, 0x20, 0x20);
        public override Color ImageMarginGradientBegin => Bg;
        public override Color ImageMarginGradientMiddle => Bg;
        public override Color ImageMarginGradientEnd => Bg;
        public override Color ToolStripDropDownBackground => Bg;
        public override Color MenuBorder => Color.FromArgb(0x3D, 0x3D, 0x3D);
    }
}
