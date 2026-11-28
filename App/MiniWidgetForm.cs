using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PredatorColdEcoApp
{
    public class MiniWidgetForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        private Label _lblText;
        private ThemePalette _theme;
        private readonly Action _onOpenMain;

        public MiniWidgetForm(ThemePalette theme, Action onOpenMain)
        {
            _theme = theme;
            _onOpenMain = onOpenMain;

            this.FormBorderStyle = FormBorderStyle.None;
            this.TopMost = true;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.Manual;
            var area = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point(area.Right - 430, area.Bottom - 44);
            this.Size = new Size(418, 34);
            this.Opacity = 0.93;

            _lblText = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI Semibold", 9f),
                Text = "PredatorColdEco  |  Loading...",
                Cursor = Cursors.Hand
            };
            _lblText.MouseDown += (s, e) => {
                if (e.Button == MouseButtons.Left && e.Clicks == 1)
                {
                    ReleaseCapture();
                    SendMessage(this.Handle, 0xA1, 0x2, 0);
                }
            };
            _lblText.DoubleClick += (s, e) => { if (_onOpenMain != null) _onOpenMain(); };

            this.Controls.Add(_lblText);
            ApplyTheme(theme);
        }

        public void ApplyTheme(ThemePalette theme)
        {
            _theme = theme;
            this.BackColor = theme.CardBg;
            _lblText.ForeColor = theme.Accent;
            this.Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(_theme.Accent, 1.5f))
                e.Graphics.DrawRectangle(pen, 0, 0, this.Width - 1, this.Height - 1);
        }

        public void UpdateSummary(string modeShort, string temp, string batRate, string gpuShort)
        {
            _lblText.Text = modeShort + "  |  " + temp + "  |  " + batRate + "  |  GPU: " + gpuShort;
        }
    }
}
