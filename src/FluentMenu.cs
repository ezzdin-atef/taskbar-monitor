using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TaskbarMonitor
{
    /// <summary>Right-click menu drawn like a Windows 11 context menu.</summary>
    internal sealed class FluentMenu : ContextMenuStrip
    {
        public FluentMenu()
        {
            ShowImageMargin = false;
            Renderer = new FluentRenderer();
        }

        public void Add(string text, Action click)
        {
            Items.Add(new ToolStripMenuItem(text, null, delegate { click(); }));
        }

        public void ApplyScale(float scale)
        {
            Font = Fonts.Text(14 * scale);
            Padding = new Padding((int)(4 * scale));
            foreach (ToolStripItem item in Items)
                if (item is ToolStripMenuItem) item.Padding = new Padding(0, (int)(5 * scale), 0, (int)(5 * scale));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle);
        }

        private sealed class FluentRenderer : ToolStripRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                e.Graphics.Clear(Theme.Current.Back);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!e.Item.Selected) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.FillRound(e.Graphics, Theme.Current.Track, new RectangleF(2, 1, e.Item.Width - 4, e.Item.Height - 2), 4);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = Theme.Current.Text;
                e.TextRectangle = new Rectangle(e.TextRectangle.X, 0, e.TextRectangle.Width, e.Item.Height);
                e.TextFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
                base.OnRenderItemText(e);
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                using (var pen = new Pen(Theme.Current.Track))
                    e.Graphics.DrawLine(pen, 0, e.Item.Height / 2, e.Item.Width, e.Item.Height / 2);
            }
        }
    }
}
