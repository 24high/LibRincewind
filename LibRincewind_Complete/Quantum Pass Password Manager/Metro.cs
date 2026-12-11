using System;
using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Quantum_Pass_Password_Manager
{
    /// <summary>
    /// Colours, fonts and metrics of the light Metro theme.
    ///
    /// All pixel sizes in the UI are written for 96 DPI and passed through <see cref="S"/>. The
    /// process is made DPI-aware in Program.Main before anything touches this class, so
    /// <see cref="Dpi"/> is the real system DPI and nothing is bitmap-stretched by Windows.
    /// </summary>
    internal static class Theme
    {
        public static readonly Color Accent = Color.FromArgb(0, 120, 215);
        public static readonly Color AccentHover = Color.FromArgb(0, 103, 192);
        public static readonly Color AccentPressed = Color.FromArgb(0, 84, 153);
        public static readonly Color AccentSoft = Color.FromArgb(222, 236, 249);

        public static readonly Color Window = Color.White;
        public static readonly Color Pane = Color.FromArgb(243, 243, 243);
        public static readonly Color Hover = Color.FromArgb(230, 230, 230);
        public static readonly Color Pressed = Color.FromArgb(214, 214, 214);
        public static readonly Color Line = Color.FromArgb(224, 224, 224);
        public static readonly Color FieldLine = Color.FromArgb(138, 138, 138);

        public static readonly Color Text = Color.FromArgb(27, 27, 27);
        public static readonly Color TextMuted = Color.FromArgb(100, 100, 100);
        public static readonly Color TextDisabled = Color.FromArgb(165, 165, 165);

        public static readonly Color Danger = Color.FromArgb(196, 43, 28);
        public static readonly Color DangerHover = Color.FromArgb(173, 38, 24);
        public static readonly Color DangerPressed = Color.FromArgb(150, 33, 21);
        public static readonly Color Warning = Color.FromArgb(157, 93, 0);
        public static readonly Color Success = Color.FromArgb(16, 124, 16);

        public static readonly Font Body = new Font("Segoe UI", 10F);
        public static readonly Font Small = new Font("Segoe UI", 9F);
        public static readonly Font Caption = new Font("Segoe UI Semibold", 8F);
        public static readonly Font Subtitle = new Font("Segoe UI", 12F);
        public static readonly Font SubtitleBold = new Font("Segoe UI Semibold", 12F);
        public static readonly Font Heading = new Font("Segoe UI Light", 20F);
        public static readonly Font Display = new Font("Segoe UI Light", 34F);

        /// <summary>Icon font (Segoe Fluent Icons on Windows 11, Segoe MDL2 Assets on 10), or null.</summary>
        public static readonly Font Glyphs;
        public static readonly Font GlyphsSmall;

        public static readonly float Dpi;

        // Code points shared by Segoe MDL2 Assets and Segoe Fluent Icons.
        public const string GlyphMinimize = "";
        public const string GlyphMaximize = "";
        public const string GlyphRestore = "";
        public const string GlyphClose = "";
        public const string GlyphAdd = "";
        public const string GlyphDelete = "";
        public const string GlyphRename = "";
        public const string GlyphNew = "";
        public const string GlyphOpen = "";
        public const string GlyphSaveAs = "";
        public const string GlyphLock = "";
        public const string GlyphCopy = "";
        public const string GlyphView = "";
        public const string GlyphHide = "";
        public const string GlyphGenerate = "";
        public const string GlyphSettings = "";
        public const string GlyphRecent = "";

        static Theme()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                Dpi = g.DpiX;

            string family = Installed("Segoe Fluent Icons") ? "Segoe Fluent Icons"
                          : Installed("Segoe MDL2 Assets") ? "Segoe MDL2 Assets"
                          : null;
            if (family != null)
            {
                Glyphs = new Font(family, 11F);
                GlyphsSmall = new Font(family, 8F);
            }
        }

        /// <summary>Scales a 96-DPI pixel size to the current DPI.</summary>
        public static int S(int px)
        {
            return (int)Math.Round(px * Dpi / 96f);
        }

        private static bool Installed(string family)
        {
            using (InstalledFontCollection fonts = new InstalledFontCollection())
            {
                foreach (FontFamily f in fonts.Families)
                    if (string.Equals(f.Name, family, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>A 1-pixel divider line.</summary>
        public static Panel Rule(DockStyle dock)
        {
            Panel p = new Panel();
            p.Dock = dock;
            p.BackColor = Line;
            if (dock == DockStyle.Left || dock == DockStyle.Right) p.Width = 1; else p.Height = 1;
            return p;
        }
    }

    internal enum ButtonKind { Subtle, Accent, Standard, Danger, Chrome, ChromeClose }

    /// <summary>
    /// Flat button: optional icon glyph plus text, hover and pressed states, keyboard support.
    /// Implements IButtonControl so dialogs can use it as AcceptButton / CancelButton.
    /// </summary>
    internal class MetroButton : Control, IButtonControl
    {
        private bool hover, pressed, isDefault;
        private ButtonKind kind = ButtonKind.Subtle;
        private string glyph;

        /// <summary>Shown when the icon font is missing and the button has no text.</summary>
        public string Fallback;
        public Font GlyphFont;
        public bool AlignLeft;

        public MetroButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable | ControlStyles.StandardClick, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            Cursor = Cursors.Hand;
            Font = Theme.Body;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
        }

        public ButtonKind Kind
        {
            get { return kind; }
            set { kind = value; Invalidate(); }
        }

        public string Glyph
        {
            get { return glyph; }
            set { glyph = value; Invalidate(); }
        }

        public DialogResult DialogResult { get; set; }

        public void NotifyDefault(bool value)
        {
            isDefault = value;
            Invalidate();
        }

        public void PerformClick()
        {
            if (Enabled && Visible) OnClick(EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e)
        {
            // Like Button: the owning dialog's result is set first, so a Click handler can
            // still veto closing by setting it back to None.
            Form form = FindForm();
            if (form != null && DialogResult != DialogResult.None) form.DialogResult = DialogResult;
            base.OnClick(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Enter || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space) { pressed = true; Invalidate(); }
            else if (e.KeyCode == Keys.Enter) { e.Handled = true; PerformClick(); }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Space && pressed)
            {
                pressed = false;
                Invalidate();
                PerformClick();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; pressed = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            pressed = false;
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AccessibleName = Text; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); pressed = false; Invalidate(); }

        private Font IconFont
        {
            get { return GlyphFont ?? Theme.Glyphs; }
        }

        private bool ShowsGlyph
        {
            get { return !string.IsNullOrEmpty(glyph) && IconFont != null; }
        }

        private string ShownText
        {
            get { return !ShowsGlyph && string.IsNullOrEmpty(Text) ? Fallback : Text; }
        }

        private const TextFormatFlags Measure =
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        /// <summary>Width that fits the content with comfortable side padding.</summary>
        public int PreferredWidth()
        {
            string text = ShownText;
            bool hasText = !string.IsNullOrEmpty(text);
            int w = 0;
            if (ShowsGlyph) w += TextRenderer.MeasureText(glyph, IconFont, Size.Empty, Measure).Width;
            if (hasText) w += TextRenderer.MeasureText(text, Font, Size.Empty, Measure).Width;
            if (ShowsGlyph && hasText) w += Theme.S(8);
            return w + 2 * Theme.S(hasText ? 14 : 10);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBack = Parent != null ? Parent.BackColor : Theme.Window;
            Color back = parentBack;
            Color fore = Enabled ? Theme.Text : Theme.TextDisabled;
            bool border = false;

            switch (kind)
            {
                case ButtonKind.Accent:
                    back = !Enabled ? Theme.Hover : pressed ? Theme.AccentPressed : hover ? Theme.AccentHover : Theme.Accent;
                    fore = Enabled ? Color.White : Theme.TextDisabled;
                    break;
                case ButtonKind.Danger:
                    back = !Enabled ? Theme.Hover : pressed ? Theme.DangerPressed : hover ? Theme.DangerHover : Theme.Danger;
                    fore = Enabled ? Color.White : Theme.TextDisabled;
                    break;
                case ButtonKind.Standard:
                    back = !Enabled ? Theme.Pane : pressed ? Theme.Pressed : hover ? Theme.Hover : Theme.Window;
                    border = true;
                    break;
                case ButtonKind.ChromeClose:
                    if (Enabled && (hover || pressed))
                    {
                        back = pressed ? Color.FromArgb(241, 112, 122) : Color.FromArgb(232, 17, 35);
                        fore = Color.White;
                    }
                    break;
                default:   // Subtle, Chrome
                    if (Enabled && pressed) back = Theme.Pressed;
                    else if (Enabled && hover) back = Theme.Hover;
                    break;
            }

            g.Clear(back);
            if (border)
                using (Pen p = new Pen(Theme.Line))
                    g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);

            DrawContent(g, fore);

            if (Focused && ShowFocusCues)
            {
                Color ring = kind == ButtonKind.Accent || kind == ButtonKind.Danger ? Color.White : Theme.Text;
                using (Pen p = new Pen(ring))
                {
                    int inset = Theme.S(3);
                    g.DrawRectangle(p, inset, inset, Width - 2 * inset - 1, Height - 2 * inset - 1);
                }
            }
            else if (isDefault && kind == ButtonKind.Standard)
            {
                using (Pen p = new Pen(Theme.Accent))
                    g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            }
        }

        private void DrawContent(Graphics g, Color fore)
        {
            string text = ShownText;
            bool hasText = !string.IsNullOrEmpty(text);
            bool hasGlyph = ShowsGlyph;
            if (!hasText && !hasGlyph) return;

            const TextFormatFlags flags = Measure | TextFormatFlags.VerticalCenter;
            int gw = hasGlyph ? TextRenderer.MeasureText(g, glyph, IconFont, Size.Empty, Measure).Width : 0;
            int tw = hasText ? TextRenderer.MeasureText(g, text, Font, Size.Empty, Measure).Width : 0;
            int gap = hasGlyph && hasText ? Theme.S(8) : 0;
            int x = AlignLeft ? Theme.S(12) : Math.Max(0, (Width - gw - gap - tw) / 2);

            if (hasGlyph)
                TextRenderer.DrawText(g, glyph, IconFont, new Rectangle(x, 0, gw + 2, Height), fore, flags);
            if (hasText)
            {
                int tx = x + gw + gap;
                TextRenderer.DrawText(g, text, Font, new Rectangle(tx, 0, Math.Max(0, Width - tx), Height), fore,
                                      flags | TextFormatFlags.EndEllipsis);
            }
        }
    }

    /// <summary>
    /// Text field with a light border and an accent underline while focused. The real
    /// TextBox is <see cref="Box"/>; this only frames it.
    /// </summary>
    internal class MetroTextField : Control
    {
        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        public readonly TextBox Box = new TextBox();
        private string cue;

        public MetroTextField(bool multiline)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = Theme.Window;
            Cursor = Cursors.IBeam;

            Box.BorderStyle = BorderStyle.None;
            Box.Font = Theme.Body;
            Box.ForeColor = Theme.Text;
            Box.BackColor = Theme.Window;
            Box.Multiline = multiline;
            if (multiline)
            {
                Box.ScrollBars = ScrollBars.Vertical;
                Box.AcceptsReturn = true;
            }
            Controls.Add(Box);

            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Box.ReadOnlyChanged += delegate { SyncColors(); };
            Box.EnabledChanged += delegate { SyncColors(); };
            // Toggling UseSystemPasswordChar recreates the native control, which drops the cue.
            Box.HandleCreated += delegate { ApplyCue(); };
        }

        /// <summary>Grey hint shown while the field is empty (single-line fields only).</summary>
        public string Cue
        {
            get { return cue; }
            set { cue = value; ApplyCue(); }
        }

        public override string Text
        {
            get { return Box.Text; }
            set { Box.Text = value ?? ""; }
        }

        public bool Masked
        {
            get { return Box.UseSystemPasswordChar; }
            set { if (Box.UseSystemPasswordChar != value) Box.UseSystemPasswordChar = value; }
        }

        private void ApplyCue()
        {
            if (Box.IsHandleCreated && !Box.Multiline)
                SendMessage(Box.Handle, EM_SETCUEBANNER, (IntPtr)1, cue ?? "");
        }

        private void SyncColors()
        {
            Color back = Box.ReadOnly || !Box.Enabled ? Theme.Pane : Theme.Window;
            Box.BackColor = back;
            BackColor = back;
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int px = Theme.S(10);
            if (Box.Multiline)
            {
                int py = Theme.S(8);
                Box.SetBounds(px, py, Math.Max(0, Width - 2 * px + Theme.S(4)), Math.Max(0, Height - 2 * py));
            }
            else
            {
                int h = Box.PreferredHeight;
                Box.SetBounds(px, Math.Max(0, (Height - h) / 2), Math.Max(0, Width - 2 * px), h);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Box.Focus();
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            Box.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            using (Pen p = new Pen(Theme.Line))
                g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);

            bool focused = Box.Focused;
            int thickness = focused ? Theme.S(2) : 1;
            using (SolidBrush b = new SolidBrush(focused ? Theme.Accent : Theme.FieldLine))
                g.FillRectangle(b, 0, Height - thickness, Width, thickness);
        }
    }

    /// <summary>Owner-drawn list: tall rows, hover shade, accent bar on the selected row.</summary>
    internal class MetroListBox : ListBox
    {
        private int hover = -1;

        public MetroListBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            IntegralHeight = false;
            Font = Theme.Body;
            ForeColor = Theme.Text;
            ItemHeight = Theme.S(38);
        }

        /// <summary>Repaints one row after its object's text changed.</summary>
        public void RefreshAt(int index)
        {
            if (index >= 0 && index < Items.Count) RefreshItem(index);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Rectangle r = e.Bounds;
            if (e.Index < 0 || e.Index >= Items.Count)
            {
                using (SolidBrush b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, r);
                return;
            }

            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color back = selected ? Theme.AccentSoft
                       : e.Index == hover ? (BackColor == Theme.Window ? Theme.Pane : Theme.Hover)
                       : BackColor;
            using (SolidBrush b = new SolidBrush(back)) e.Graphics.FillRectangle(b, r);

            if (selected)
                using (SolidBrush b = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(b, r.X, r.Y + Theme.S(8), Theme.S(3), r.Height - Theme.S(16));

            Rectangle tr = new Rectangle(r.X + Theme.S(16), r.Y, Math.Max(0, r.Width - Theme.S(24)), r.Height);
            TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, tr, Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = IndexFromPoint(e.Location);
            if (i != hover)
            {
                int old = hover;
                hover = i;
                InvalidateRow(old);
                InvalidateRow(i);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            int old = hover;
            hover = -1;
            InvalidateRow(old);
        }

        private void InvalidateRow(int i)
        {
            if (i >= 0 && i < Items.Count) Invalidate(GetItemRectangle(i));
        }
    }

    /// <summary>
    /// Borderless window with its own title bar, a 1-pixel accent frame, a drop shadow, and
    /// (when resizable) resize handles on the edges.
    /// </summary>
    internal class MetroForm : Form
    {
        private const int WM_NCHITTEST = 0x84;
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        protected readonly Panel TitleBar;
        private readonly Label titleLabel;
        private readonly MetroButton maxButton;
        private readonly bool resizable;
        private bool active;

        public MetroForm(bool resizable, bool minMax)
        {
            this.resizable = resizable;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            DoubleBuffered = true;

            // The side and bottom padding is the grab area for resizing; the child controls
            // would otherwise cover the edge and swallow the hit test.
            int edge = resizable ? Theme.S(5) : 1;
            Padding = new Padding(edge, 1, edge, edge);

            TitleBar = new Panel();
            TitleBar.Dock = DockStyle.Top;
            TitleBar.Height = Theme.S(36);
            TitleBar.BackColor = Theme.Window;

            titleLabel = new Label();
            titleLabel.Dock = DockStyle.Fill;
            titleLabel.TextAlign = ContentAlignment.MiddleLeft;
            titleLabel.Font = Theme.Small;
            titleLabel.ForeColor = Theme.TextMuted;
            titleLabel.Padding = new Padding(Theme.S(12), 0, 0, 0);
            titleLabel.AutoEllipsis = true;
            titleLabel.UseMnemonic = false;
            TitleBar.Controls.Add(titleLabel);

            // Docked right: the last one added sits furthest right.
            if (minMax)
            {
                MetroButton min = ChromeButton(Theme.GlyphMinimize, "_", ButtonKind.Chrome);
                min.Click += delegate { WindowState = FormWindowState.Minimized; };
                TitleBar.Controls.Add(min);

                maxButton = ChromeButton(Theme.GlyphMaximize, "[]", ButtonKind.Chrome);
                maxButton.Click += delegate { ToggleMaximize(); };
                TitleBar.Controls.Add(maxButton);
            }
            MetroButton close = ChromeButton(Theme.GlyphClose, "X", ButtonKind.ChromeClose);
            close.Click += delegate { Close(); };
            TitleBar.Controls.Add(close);

            titleLabel.MouseDown += TitleMouseDown;
            TitleBar.MouseDown += TitleMouseDown;

            Controls.Add(TitleBar);
        }

        private static MetroButton ChromeButton(string glyph, string fallback, ButtonKind kind)
        {
            MetroButton b = new MetroButton();
            b.Kind = kind;
            b.Glyph = glyph;
            b.Fallback = fallback;
            b.GlyphFont = Theme.GlyphsSmall;
            b.Dock = DockStyle.Right;
            b.Width = Theme.S(46);
            b.TabStop = false;
            b.Cursor = Cursors.Default;
            return b;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;   // CS_DROPSHADOW
                cp.Style |= 0x00020000;        // WS_MINIMIZEBOX: lets a taskbar click minimise it
                return cp;
            }
        }

        /// <summary>Keeps the title bar docked first, above everything a subclass adds.</summary>
        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            if (TitleBar != null && e.Control != TitleBar) TitleBar.SendToBack();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            titleLabel.Text = Text;
        }

        private void TitleMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks == 2)
            {
                if (maxButton != null) ToggleMaximize();
                return;
            }
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }

        protected void ToggleMaximize()
        {
            if (WindowState == FormWindowState.Maximized)
            {
                WindowState = FormWindowState.Normal;
                return;
            }
            // A borderless window maximises over the taskbar unless told otherwise. The bounds
            // are relative to the monitor the window is on.
            Screen screen = Screen.FromHandle(Handle);
            Rectangle wa = screen.WorkingArea;
            MaximizedBounds = new Rectangle(wa.X - screen.Bounds.X, wa.Y - screen.Bounds.Y, wa.Width, wa.Height);
            WindowState = FormWindowState.Maximized;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (maxButton != null)
                maxButton.Glyph = WindowState == FormWindowState.Maximized ? Theme.GlyphRestore : Theme.GlyphMaximize;
            Invalidate();
        }

        protected override void OnActivated(EventArgs e) { base.OnActivated(e); active = true; Invalidate(); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); active = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(active ? Theme.Accent : Theme.FieldLine))
                e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != WM_NCHITTEST || !resizable || WindowState != FormWindowState.Normal) return;
            if (m.Result.ToInt64() != HTCLIENT) return;

            long lp = m.LParam.ToInt64();
            Point p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
            int grip = Theme.S(6);
            bool left = p.X < grip, right = p.X >= ClientSize.Width - grip;
            bool top = p.Y < grip, bottom = p.Y >= ClientSize.Height - grip;

            int hit = 0;
            if (top && left) hit = 13;            // HTTOPLEFT
            else if (top && right) hit = 14;      // HTTOPRIGHT
            else if (bottom && left) hit = 16;    // HTBOTTOMLEFT
            else if (bottom && right) hit = 17;   // HTBOTTOMRIGHT
            else if (left) hit = 10;              // HTLEFT
            else if (right) hit = 11;             // HTRIGHT
            else if (top) hit = 12;               // HTTOP
            else if (bottom) hit = 15;            // HTBOTTOM
            if (hit != 0) m.Result = (IntPtr)hit;
        }
    }
}
