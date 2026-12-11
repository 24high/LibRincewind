using System.Drawing;
using System.Windows.Forms;

namespace Quantum_Pass_Password_Manager
{
    // The layout is built in code rather than by the Windows Forms designer: the Metro
    // controls size themselves from the system DPI (Theme.S), which the designer cannot
    // express. Opening this form in the designer is therefore not supported.
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
                components.Dispose();
            base.Dispose(disposing);
        }

        private ToolTip tips;
        private Timer clipboardTimer;

        // Command bar and status bar
        private MetroButton cmdNew, cmdOpen, cmdSaveAs, cmdLock, cmdSettings;
        private Label statusLeft, statusRight;

        // Start page (no vault open)
        private Panel startPage, startCenter;
        private MetroButton startNew, startOpen, startRecent;

        // Vault page
        private Panel vaultPage;
        private MetroListBox categoryList, entryList;
        private MetroButton catAdd, catRename, catDelete, entryAdd, entryDelete;

        // Details
        private Panel detailsContent;
        private Label detailsEmpty, detailsHeading, protectionHint;
        private MetroButton pwKind;
        private MetroTextField titleField, usernameField, notesField;
        private MetroSecureField passwordField;   // never a String: see SecureField.cs
        private MetroButton pwShow, pwGenerate, pwCopy, saveEntry, revertEntry;

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            tips = new ToolTip(components);
            clipboardTimer = new Timer(components);
            clipboardTimer.Interval = 7000;

            SuspendLayout();
            Text = "Quantum Pass";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Theme.S(1180), Theme.S(740));
            MinimumSize = new Size(Theme.S(900), Theme.S(560));
            KeyPreview = true;

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.BackColor = Theme.Window;

            BuildStartPage();
            BuildVaultPage();
            body.Controls.Add(vaultPage);
            body.Controls.Add(startPage);

            // Order matters: Fill first, then the bars (MetroForm keeps its title bar on top).
            Controls.Add(body);
            Controls.Add(BuildStatusBar());
            Controls.Add(BuildCommandBar());

            ResumeLayout(false);
        }

        // ---------------------------------------------------------------- bars ---

        private Panel BuildCommandBar()
        {
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = Theme.S(50);
            bar.BackColor = Theme.Window;

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.WrapContents = false;
            flow.Padding = new Padding(Theme.S(8), Theme.S(6), 0, 0);
            flow.BackColor = Theme.Window;

            cmdNew = Command(Theme.GlyphNew, "New vault", "Create a new vault (Ctrl+Shift+N)");
            cmdOpen = Command(Theme.GlyphOpen, "Open", "Open a vault (Ctrl+O)");
            cmdSaveAs = Command(Theme.GlyphSaveAs, "Save as", "Save a copy of the vault under a new name");
            cmdLock = Command(Theme.GlyphLock, "Lock", "Forget the master password and close the vault (Ctrl+L)");

            Panel separator = new Panel();
            separator.BackColor = Theme.Line;
            separator.Size = new Size(1, Theme.S(22));
            separator.Margin = new Padding(Theme.S(8), Theme.S(8), Theme.S(8), 0);

            cmdSettings = Command(Theme.GlyphSettings, "Settings", "Choose the random number source");

            Panel separator2 = new Panel();
            separator2.BackColor = Theme.Line;
            separator2.Size = new Size(1, Theme.S(22));
            separator2.Margin = new Padding(Theme.S(8), Theme.S(8), Theme.S(8), 0);

            flow.Controls.AddRange(new Control[] { cmdNew, cmdOpen, cmdSaveAs, separator, cmdLock, separator2, cmdSettings });
            bar.Controls.Add(flow);
            bar.Controls.Add(Theme.Rule(DockStyle.Bottom));
            return bar;
        }

        private MetroButton Command(string glyph, string text, string tip)
        {
            MetroButton b = new MetroButton();
            b.Kind = ButtonKind.Subtle;
            b.Glyph = glyph;
            b.Text = text;
            b.Height = Theme.S(36);
            b.Width = b.PreferredWidth();
            b.Margin = new Padding(Theme.S(2), 0, Theme.S(2), 0);
            tips.SetToolTip(b, tip);
            return b;
        }

        private Panel BuildStatusBar()
        {
            Panel bar = new Panel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = Theme.S(28);
            bar.BackColor = Theme.Pane;

            statusLeft = new Label();
            statusLeft.Dock = DockStyle.Fill;
            statusLeft.TextAlign = ContentAlignment.MiddleLeft;
            statusLeft.Font = Theme.Small;
            statusLeft.ForeColor = Theme.TextMuted;
            statusLeft.Padding = new Padding(Theme.S(12), 0, 0, 0);
            statusLeft.AutoEllipsis = true;
            statusLeft.UseMnemonic = false;

            statusRight = new Label();
            statusRight.Dock = DockStyle.Right;
            statusRight.Width = Theme.S(380);
            statusRight.TextAlign = ContentAlignment.MiddleRight;
            statusRight.Font = Theme.Small;
            statusRight.ForeColor = Theme.TextMuted;
            statusRight.Padding = new Padding(0, 0, Theme.S(12), 0);
            statusRight.UseMnemonic = false;

            bar.Controls.Add(statusLeft);
            bar.Controls.Add(statusRight);
            bar.Controls.Add(Theme.Rule(DockStyle.Top));
            return bar;
        }

        // ---------------------------------------------------------- start page ---

        private void BuildStartPage()
        {
            startPage = new Panel();
            startPage.Dock = DockStyle.Fill;
            startPage.BackColor = Theme.Window;

            startCenter = new Panel();
            startCenter.Size = new Size(Theme.S(580), Theme.S(320));
            startCenter.BackColor = Theme.Window;

            Label title = new Label();
            title.Text = "Quantum Pass";
            title.Font = Theme.Display;
            title.ForeColor = Theme.Text;
            title.AutoSize = false;
            title.SetBounds(0, 0, startCenter.Width, Theme.S(72));

            Label text = new Label();
            text.Text = "A password vault built on honey encryption. A wrong master password is never " +
                        "rejected: it shows plausible decoys instead, so a stolen vault gives a brute " +
                        "forcer nothing to recognise the right one by.";
            text.Font = Theme.Subtitle;
            text.ForeColor = Theme.TextMuted;
            text.AutoSize = false;
            text.SetBounds(Theme.S(4), Theme.S(80), startCenter.Width - Theme.S(4), Theme.S(96));

            startNew = new MetroButton();
            startNew.Kind = ButtonKind.Accent;
            startNew.Glyph = Theme.GlyphNew;
            startNew.Text = "New vault";
            startNew.SetBounds(Theme.S(4), Theme.S(196), Theme.S(190), Theme.S(42));

            startOpen = new MetroButton();
            startOpen.Kind = ButtonKind.Standard;
            startOpen.Glyph = Theme.GlyphOpen;
            startOpen.Text = "Open vault";
            startOpen.SetBounds(Theme.S(206), Theme.S(196), Theme.S(190), Theme.S(42));

            startRecent = new MetroButton();
            startRecent.Kind = ButtonKind.Subtle;
            startRecent.Glyph = Theme.GlyphRecent;
            startRecent.AlignLeft = true;
            startRecent.SetBounds(0, Theme.S(256), startCenter.Width, Theme.S(38));

            startCenter.Controls.AddRange(new Control[] { title, text, startNew, startOpen, startRecent });
            startPage.Controls.Add(startCenter);
            startPage.Resize += delegate { CenterStart(); };
        }

        private void CenterStart()
        {
            startCenter.Location = new Point(
                System.Math.Max(Theme.S(24), (startPage.Width - startCenter.Width) / 2),
                System.Math.Max(Theme.S(24), (startPage.Height - startCenter.Height) / 2 - Theme.S(30)));
        }

        // ---------------------------------------------------------- vault page ---

        private void BuildVaultPage()
        {
            vaultPage = new Panel();
            vaultPage.Dock = DockStyle.Fill;
            vaultPage.BackColor = Theme.Window;
            vaultPage.Visible = false;

            categoryList = new MetroListBox();
            catAdd = HeaderButton(Theme.GlyphAdd, "+", "New category");
            catRename = HeaderButton(Theme.GlyphRename, "R", "Rename category (F2)");
            catDelete = HeaderButton(Theme.GlyphDelete, "-", "Delete category");
            Panel categories = Column("Categories", Theme.Pane, Theme.S(230), categoryList, catAdd, catRename, catDelete);

            entryList = new MetroListBox();
            entryAdd = HeaderButton(Theme.GlyphAdd, "+", "New entry (Ctrl+N)");
            entryDelete = HeaderButton(Theme.GlyphDelete, "-", "Delete entry (Del)");
            Panel entries = Column("Entries", Theme.Window, Theme.S(290), entryList, entryAdd, entryDelete);

            Panel details = BuildDetails();

            // Docked left: the last one added sits furthest left.
            vaultPage.Controls.Add(details);
            vaultPage.Controls.Add(entries);
            vaultPage.Controls.Add(categories);
        }

        private MetroButton HeaderButton(string glyph, string fallback, string tip)
        {
            MetroButton b = new MetroButton();
            b.Kind = ButtonKind.Subtle;
            b.Glyph = glyph;
            b.Fallback = fallback;
            b.Dock = DockStyle.Right;
            b.Width = Theme.S(38);
            tips.SetToolTip(b, tip);
            b.AccessibleName = tip;
            return b;
        }

        private static Panel Column(string caption, Color back, int width, MetroListBox list, params MetroButton[] buttons)
        {
            Panel column = new Panel();
            column.Dock = DockStyle.Left;
            column.Width = width;
            column.BackColor = back;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = Theme.S(52);
            header.BackColor = back;
            header.Padding = new Padding(Theme.S(16), Theme.S(8), Theme.S(6), Theme.S(6));

            Label label = new Label();
            label.Dock = DockStyle.Fill;
            label.Text = caption.ToUpperInvariant();
            label.Font = Theme.Caption;
            label.ForeColor = Theme.TextMuted;
            label.TextAlign = ContentAlignment.MiddleLeft;
            header.Controls.Add(label);
            // Docked right in order: the last button ends up furthest right.
            foreach (MetroButton b in buttons) header.Controls.Add(b);

            list.Dock = DockStyle.Fill;
            list.BackColor = back;

            column.Controls.Add(list);
            column.Controls.Add(header);
            column.Controls.Add(Theme.Rule(DockStyle.Right));
            return column;
        }

        private Panel BuildDetails()
        {
            Panel column = new Panel();
            column.Dock = DockStyle.Fill;
            column.BackColor = Theme.Window;
            column.Padding = new Padding(Theme.S(36), Theme.S(18), Theme.S(36), Theme.S(18));

            detailsEmpty = new Label();
            detailsEmpty.Dock = DockStyle.Fill;
            detailsEmpty.TextAlign = ContentAlignment.MiddleCenter;
            detailsEmpty.Font = Theme.Subtitle;
            detailsEmpty.ForeColor = Theme.TextMuted;
            detailsEmpty.UseMnemonic = false;

            detailsContent = new Panel();
            detailsContent.Dock = DockStyle.Fill;
            detailsContent.BackColor = Theme.Window;

            detailsHeading = new Label();
            detailsHeading.Dock = DockStyle.Top;
            detailsHeading.Height = Theme.S(54);
            detailsHeading.Font = Theme.Heading;
            detailsHeading.ForeColor = Theme.Text;
            detailsHeading.AutoEllipsis = true;
            detailsHeading.UseMnemonic = false;
            detailsHeading.TextAlign = ContentAlignment.MiddleLeft;
            AddTop(detailsHeading);

            titleField = new MetroTextField(false);
            titleField.Cue = "Website or app name";
            AddTop(Caption("Title"));
            AddTop(Field(titleField));

            usernameField = new MetroTextField(false);
            usernameField.Cue = "User name or e-mail address";
            AddTop(Caption("Username"));
            AddTop(Field(usernameField));

            passwordField = new MetroSecureField();
            passwordField.Masked = true;
            pwShow = HeaderButton(Theme.GlyphView, "S", "Show password");
            pwGenerate = HeaderButton(Theme.GlyphGenerate, "G", "Generate a random password");
            pwCopy = HeaderButton(Theme.GlyphCopy, "C", "Copy the password (clipboard clears after 7 s)");
            Panel passwordRow = new Panel();
            passwordRow.Dock = DockStyle.Top;
            passwordRow.Height = Theme.S(34);
            passwordRow.BackColor = Theme.Window;
            passwordField.Dock = DockStyle.Fill;
            Panel gap = new Panel();
            gap.Dock = DockStyle.Right;
            gap.Width = Theme.S(6);
            passwordRow.Controls.Add(passwordField);
            passwordRow.Controls.Add(gap);
            passwordRow.Controls.Add(pwShow);
            passwordRow.Controls.Add(pwGenerate);
            passwordRow.Controls.Add(pwCopy);
            AddTop(Caption("Password"));
            AddTop(passwordRow);

            protectionHint = new Label();
            protectionHint.Dock = DockStyle.Fill;
            protectionHint.Font = Theme.Small;
            protectionHint.ForeColor = Theme.TextMuted;
            protectionHint.TextAlign = ContentAlignment.MiddleLeft;
            protectionHint.UseMnemonic = false;
            protectionHint.AutoEllipsis = true;

            // Overrides the guess whether a typed password is random or human-chosen; the
            // decoys a wrong master password produces follow that choice.
            pwKind = new MetroButton();
            pwKind.Kind = ButtonKind.Subtle;
            pwKind.Font = Theme.Small;
            pwKind.Dock = DockStyle.Right;
            pwKind.Visible = false;
            tips.SetToolTip(pwKind, "Wrong master passwords show decoys of the kind chosen here, so it " +
                                    "must match what the password really is");

            Panel hintRow = new Panel();
            hintRow.Height = Theme.S(30);
            hintRow.BackColor = Theme.Window;
            hintRow.Controls.Add(protectionHint);
            hintRow.Controls.Add(pwKind);
            AddTop(hintRow);

            AddTop(Caption("Notes"));

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = Theme.S(92);
            footer.BackColor = Theme.Window;

            Label plaintextNote = new Label();
            plaintextNote.Dock = DockStyle.Top;
            plaintextNote.Height = Theme.S(34);
            plaintextNote.Font = Theme.Small;
            plaintextNote.ForeColor = Theme.TextMuted;
            plaintextNote.TextAlign = ContentAlignment.MiddleLeft;
            plaintextNote.Text = "Only the password is encrypted. Title, username and notes are stored " +
                                 "in clear, so they cannot betray the master password.";

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.WrapContents = false;
            actions.BackColor = Theme.Window;
            actions.Padding = new Padding(0, Theme.S(8), 0, 0);

            saveEntry = new MetroButton();
            saveEntry.Kind = ButtonKind.Accent;
            saveEntry.Text = "Save";
            saveEntry.Size = new Size(Theme.S(120), Theme.S(36));
            saveEntry.Margin = new Padding(0, 0, Theme.S(8), 0);
            tips.SetToolTip(saveEntry, "Save the entry and the vault file (Ctrl+S)");

            revertEntry = new MetroButton();
            revertEntry.Kind = ButtonKind.Standard;
            revertEntry.Text = "Revert";
            revertEntry.Size = new Size(Theme.S(120), Theme.S(36));
            revertEntry.Margin = new Padding(0);

            actions.Controls.Add(saveEntry);
            actions.Controls.Add(revertEntry);
            footer.Controls.Add(actions);
            footer.Controls.Add(plaintextNote);
            detailsContent.Controls.Add(footer);
            footer.BringToFront();

            notesField = new MetroTextField(true);
            notesField.Dock = DockStyle.Fill;
            detailsContent.Controls.Add(notesField);
            notesField.BringToFront();   // docked last: takes what is left

            column.Controls.Add(detailsContent);
            column.Controls.Add(detailsEmpty);
            return column;
        }

        /// <summary>Stacks <paramref name="c"/> below everything added to the details so far.</summary>
        private void AddTop(Control c)
        {
            c.Dock = DockStyle.Top;
            detailsContent.Controls.Add(c);
            c.BringToFront();
        }

        private static Label Caption(string text)
        {
            Label l = new Label();
            l.Text = text.ToUpperInvariant();
            l.Height = Theme.S(30);
            l.Font = Theme.Caption;
            l.ForeColor = Theme.TextMuted;
            l.TextAlign = ContentAlignment.BottomLeft;
            l.Padding = new Padding(0, 0, 0, Theme.S(4));
            return l;
        }

        private static Control Field(MetroTextField f)
        {
            f.Height = Theme.S(34);
            return f;
        }
    }
}
