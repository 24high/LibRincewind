using LibRincewind_4._7._2;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Quantum_Pass_Password_Manager
{
    internal enum Tone { Normal, Warning, Danger }

    /// <summary>Fixed-size Metro dialog, laid out top to bottom.</summary>
    internal sealed class MetroDialog : MetroForm
    {
        private readonly Panel content;
        private readonly FlowLayoutPanel buttonRow;
        private readonly List<MetroButton> buttons = new List<MetroButton>();
        private readonly int innerWidth;
        private int y;

        /// <summary>Index of the button that closed the dialog, or -1.</summary>
        public int Choice = -1;

        public MetroDialog(IWin32Window owner, int width) : base(false, false)
        {
            Text = "Quantum Pass";
            ShowInTaskbar = false;
            StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
            KeyPreview = true;
            innerWidth = width;
            y = Theme.S(8);

            content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Theme.Window;
            Controls.Add(content);

            buttonRow = new FlowLayoutPanel();
            buttonRow.Dock = DockStyle.Bottom;
            buttonRow.FlowDirection = FlowDirection.RightToLeft;
            buttonRow.WrapContents = false;
            buttonRow.Height = Theme.S(66);
            buttonRow.Padding = new Padding(Theme.S(16), Theme.S(16), Theme.S(16), 0);
            buttonRow.BackColor = Theme.Pane;
            Controls.Add(buttonRow);
        }

        private int TextWidth { get { return innerWidth - 2 * Theme.S(24); } }

        public Label AddText(string text, Font font, Color color)
        {
            Size size = TextRenderer.MeasureText(text, font, new Size(TextWidth, int.MaxValue),
                                                 TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            Label l = new Label();
            l.AutoSize = false;
            l.UseMnemonic = false;
            l.Font = font;
            l.ForeColor = color;
            l.Text = text;
            l.SetBounds(Theme.S(24), y, TextWidth, size.Height + Theme.S(2));
            content.Controls.Add(l);
            y = l.Bottom + Theme.S(10);
            return l;
        }

        private void AddCaption(string caption)
        {
            if (string.IsNullOrEmpty(caption)) return;
            Label cap = new Label();
            cap.AutoSize = false;
            cap.UseMnemonic = false;
            cap.Text = caption.ToUpperInvariant();
            cap.Font = Theme.Caption;
            cap.ForeColor = Theme.TextMuted;
            cap.SetBounds(Theme.S(24), y, TextWidth, Theme.S(20));
            content.Controls.Add(cap);
            y = cap.Bottom + Theme.S(2);
        }

        public RadioButton AddRadio(string text, bool check)
        {
            RadioButton r = new RadioButton();
            r.Text = text;
            r.Font = Theme.Body;
            r.ForeColor = Theme.Text;
            r.Checked = check;
            r.UseMnemonic = false;
            r.SetBounds(Theme.S(24), y, TextWidth, Theme.S(28));
            content.Controls.Add(r);
            y = r.Bottom + Theme.S(4);
            return r;
        }

        /// <summary>Shifts the following controls right, for fields that belong to a choice above them.</summary>
        public void Indent(Control c)
        {
            c.Left += Theme.S(24);
            c.Width -= Theme.S(24);
        }

        /// <summary>A password field that never holds its content as a String.</summary>
        public MetroSecureField AddSecureField(string caption)
        {
            AddCaption(caption);
            MetroSecureField f = new MetroSecureField();
            f.SetBounds(Theme.S(24), y, TextWidth, Theme.S(34));
            content.Controls.Add(f);
            y = f.Bottom + Theme.S(10);
            return f;
        }

        public MetroTextField AddField(string caption, bool masked, string initial)
        {
            AddCaption(caption);

            MetroTextField f = new MetroTextField(false);
            f.Masked = masked;
            f.Text = initial ?? "";
            f.SetBounds(Theme.S(24), y, TextWidth, Theme.S(34));
            content.Controls.Add(f);
            y = f.Bottom + Theme.S(10);
            return f;
        }

        /// <summary>A red message line, empty until validation fails. Its space is always reserved.</summary>
        public Label AddError()
        {
            Label l = new Label();
            l.AutoSize = false;
            l.UseMnemonic = false;
            l.Font = Theme.Small;
            l.ForeColor = Theme.Danger;
            l.SetBounds(Theme.S(24), y, TextWidth, Theme.S(22));
            content.Controls.Add(l);
            y = l.Bottom + Theme.S(4);
            return l;
        }

        public MetroButton AddButton(string text, ButtonKind kind)
        {
            MetroButton b = new MetroButton();
            b.Kind = kind;
            b.Text = text;
            b.DialogResult = DialogResult.OK;
            b.Size = new Size(Math.Max(Theme.S(100), b.PreferredWidth()), Theme.S(34));
            b.Margin = new Padding(Theme.S(8), 0, 0, 0);
            int index = buttons.Count;
            b.Click += delegate { Choice = index; };
            buttons.Add(b);
            return b;
        }

        /// <summary>Places the buttons and sizes the dialog to its content.</summary>
        public void Finish()
        {
            // Right-to-left flow: the first one added sits on the right, so add in reverse and
            // the primary button (index 0) ends up leftmost, as in Windows dialogs.
            for (int i = buttons.Count - 1; i >= 0; i--) buttonRow.Controls.Add(buttons[i]);

            if (buttons.Count > 0)
            {
                AcceptButton = buttons[0];
                CancelButton = buttons[buttons.Count - 1];
            }

            ClientSize = new Size(innerWidth + Padding.Horizontal,
                                  Padding.Vertical + TitleBar.Height + y + Theme.S(10) + buttonRow.Height);
        }
    }

    /// <summary>The app's dialogs, all in the Metro style.</summary>
    internal static class MetroDialogs
    {
        /// <summary>
        /// Shows a message with one or more buttons; the first is the primary one. Returns the
        /// index of the button pressed, or -1 if the dialog was closed.
        /// </summary>
        public static int Ask(IWin32Window owner, string title, string message, Tone tone, params string[] buttons)
        {
            if (buttons == null || buttons.Length == 0) buttons = new[] { "OK" };

            using (MetroDialog d = new MetroDialog(owner, Theme.S(480)))
            {
                Color headingColor = tone == Tone.Danger ? Theme.Danger : tone == Tone.Warning ? Theme.Warning : Theme.Text;
                d.AddText(title, Theme.SubtitleBold, headingColor);
                d.AddText(message, Theme.Body, Theme.Text);

                for (int i = 0; i < buttons.Length; i++)
                {
                    ButtonKind kind = i > 0 ? ButtonKind.Standard
                                    : tone == Tone.Danger && buttons.Length > 1 ? ButtonKind.Danger
                                    : ButtonKind.Accent;
                    d.AddButton(buttons[i], kind);
                }
                d.Finish();
                d.ShowDialog(owner);
                return d.Choice;
            }
        }

        public static void Error(IWin32Window owner, string title, string message)
        {
            Ask(owner, title, message, Tone.Danger, "OK");
        }

        /// <summary>
        /// Asks for one line of text. <paramref name="validate"/> returns an error message, or
        /// null when the (trimmed) input is acceptable. Returns null if cancelled.
        /// </summary>
        public static string Prompt(IWin32Window owner, string title, string message, string initial,
                                    Func<string, string> validate)
        {
            using (MetroDialog d = new MetroDialog(owner, Theme.S(460)))
            {
                d.AddText(title, Theme.SubtitleBold, Theme.Text);
                if (!string.IsNullOrEmpty(message)) d.AddText(message, Theme.Body, Theme.TextMuted);
                MetroTextField field = d.AddField(null, false, initial);
                Label error = d.AddError();

                MetroButton ok = d.AddButton("OK", ButtonKind.Accent);
                d.AddButton("Cancel", ButtonKind.Standard);
                ok.Click += delegate
                {
                    string problem = validate == null ? null : validate(field.Text.Trim());
                    if (problem != null)
                    {
                        error.Text = problem;
                        d.Choice = -1;
                        d.DialogResult = DialogResult.None;
                        field.Box.Focus();
                    }
                };

                d.Finish();
                d.Shown += delegate { field.Box.Focus(); field.Box.SelectAll(); };
                d.ShowDialog(owner);
                return d.Choice == 0 ? field.Text.Trim() : null;
            }
        }

        /// <summary>
        /// Asks for the master password. When creating a vault it must be typed twice: nothing
        /// can check it later, so a typo made here would lock the owner out for good.
        /// Returns a pinned buffer the caller releases with <see cref="SecretMemory.Free"/>, or
        /// null if cancelled. The password is never a String on the way: the fields keep it in
        /// SecureStrings and the two entries are compared as wiped buffers.
        /// </summary>
        public static char[] AskMasterPassword(IWin32Window owner, string vaultName, bool create)
        {
            using (MetroDialog d = new MetroDialog(owner, Theme.S(500)))
            {
                d.AddText(create ? "Choose a master password" : "Unlock vault", Theme.SubtitleBold, Theme.Text);
                d.AddText(vaultName, Theme.Small, Theme.TextMuted);
                d.AddText(create
                    ? "Nothing can check or recover it later, and a wrong one is never rejected: " +
                      "it shows plausible but wrong passwords instead. Use a long passphrase; its " +
                      "length is all that protects the vault."
                    : "Quantum Pass cannot tell whether it is right. A wrong master password is not " +
                      "rejected: the entries then show plausible but wrong passwords.",
                    Theme.Body, Theme.TextMuted);

                MetroSecureField first = d.AddSecureField("Master password");
                MetroSecureField second = create ? d.AddSecureField("Repeat master password") : null;
                Label error = d.AddError();

                MetroButton ok = d.AddButton(create ? "Create vault" : "Unlock", ButtonKind.Accent);
                d.AddButton("Cancel", ButtonKind.Standard);
                ok.Click += delegate
                {
                    string problem = null;
                    if (first.Length == 0) problem = "Enter a master password.";
                    else if (second != null && !SameContent(first, second)) problem = "The two entries differ.";

                    if (problem != null)
                    {
                        error.Text = problem;
                        d.Choice = -1;
                        d.DialogResult = DialogResult.None;
                        first.Focus();
                    }
                };

                d.Finish();
                d.Shown += delegate { first.Focus(); };
                d.ShowDialog(owner);

                char[] result = d.Choice == 0 ? first.ToChars() : null;
                first.ClearSecret();
                if (second != null) second.ClearSecret();
                return result;
            }
        }

        /// <summary>
        /// Lets the user pick the random number source. Returns the new settings, or null if
        /// cancelled. Only checks the form of the input; the caller tries the source itself.
        /// </summary>
        public static AppSettings AskSettings(IWin32Window owner, AppSettings s)
        {
            using (MetroDialog d = new MetroDialog(owner, Theme.S(540)))
            {
                d.AddText("Settings", Theme.SubtitleBold, Theme.Text);
                d.AddText("Random number source", Theme.Subtitle, Theme.Text);
                d.AddText("Salts, nonces and generated passwords are drawn from it. The operating " +
                          "system CSPRNG is the right choice for almost everyone. A hardware or " +
                          "quantum source is mixed with it, never used on its own, so it cannot make " +
                          "things worse; but if it stops answering, nothing can be saved until it is back.",
                          Theme.Small, Theme.TextMuted);

                RadioButton os = d.AddRadio("Operating system CSPRNG (recommended)", s.Rng == RngSource.System);

                RadioButton hw = d.AddRadio("Hardware RNG on a serial port", s.Rng == RngSource.Hardware);
                string[] ports;
                try { ports = System.IO.Ports.SerialPort.GetPortNames(); }
                catch (Exception) { ports = new string[0]; }
                Array.Sort(ports, StringComparer.OrdinalIgnoreCase);
                MetroTextField port = d.AddField(
                    "Port" + (ports.Length > 0 ? "  (present: " + string.Join(", ", ports) + ")" : "  (none found)"),
                    false, s.HardwarePort);
                MetroTextField baud = d.AddField("Baud rate", false,
                    s.HardwareBaudRate.ToString(System.Globalization.CultureInfo.InvariantCulture));

                RadioButton q = d.AddRadio("Quantum RNG web service (LFDR)", s.Rng == RngSource.Quantum);
                MetroTextField url = d.AddField("Service URL  ({num} is replaced by the byte count)", false, s.QuantumUrl);
                Label error = d.AddError();

                foreach (Control c in new Control[] { port, baud, url }) d.Indent(c);

                EventHandler sync = delegate
                {
                    port.Enabled = baud.Enabled = hw.Checked;
                    url.Enabled = q.Checked;
                };
                os.CheckedChanged += sync;
                hw.CheckedChanged += sync;
                q.CheckedChanged += sync;
                sync(null, EventArgs.Empty);

                AppSettings result = s.Clone();
                MetroButton ok = d.AddButton("Save", ButtonKind.Accent);
                d.AddButton("Cancel", ButtonKind.Standard);
                ok.Click += delegate
                {
                    string problem = null;
                    int rate = 0;
                    if (hw.Checked)
                    {
                        if (port.Text.Trim().Length == 0) problem = "Enter the serial port, e.g. COM3.";
                        else if (!int.TryParse(baud.Text.Trim(), System.Globalization.NumberStyles.Integer,
                                               System.Globalization.CultureInfo.InvariantCulture, out rate) || rate <= 0)
                            problem = "The baud rate must be a positive whole number.";
                    }
                    else if (q.Checked)
                    {
                        string u = url.Text.Trim();
                        if (!u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                            problem = "The service URL must start with https://.";
                        else if (u.IndexOf("{num}", StringComparison.Ordinal) < 0)
                            problem = "The service URL must contain {num}.";
                    }

                    if (problem != null)
                    {
                        error.Text = problem;
                        d.Choice = -1;
                        d.DialogResult = DialogResult.None;
                        return;
                    }

                    result.Rng = hw.Checked ? RngSource.Hardware : q.Checked ? RngSource.Quantum : RngSource.System;
                    result.HardwarePort = port.Text.Trim();
                    if (rate > 0) result.HardwareBaudRate = rate;
                    result.QuantumUrl = url.Text.Trim();
                };

                d.Finish();
                d.ShowDialog(owner);
                return d.Choice == 0 ? result : null;
            }
        }

        private static bool SameContent(MetroSecureField a, MetroSecureField b)
        {
            char[] x = a.ToChars(), y = b.ToChars();
            try { return SecretMemory.Equal(x, y); }
            finally { SecretMemory.Free(x); SecretMemory.Free(y); }
        }
    }
}
