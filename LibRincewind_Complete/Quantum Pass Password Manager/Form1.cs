using LibRincewind_4._7._2;
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Quantum_Pass_Password_Manager
{
    internal partial class Form1 : MetroForm
    {
        private Vault vault;
        private VaultCategory currentCategory;
        private VaultEntry currentEntry;

        // No password is ever held here as a String: the box keeps it in a SecureString, and
        // the app reads it only as pinned buffers that are wiped right after use. Instead of
        // remembering the text to compare against, two flags say what the box still holds;
        // any edit clears both (PasswordChanged).

        /// <summary>
        /// The box holds exactly what <see cref="VaultCrypto.Reveal"/> put there, or what was
        /// just stored. It is "unchanged" and not stored again — re-storing a revealed generated
        /// password as if it had been typed would push it through the DTE, which weakens it.
        /// </summary>
        private bool revealedUnchanged;

        /// <summary>
        /// The box holds exactly what the generator put there, until it is saved or edited.
        /// Only then is it stored without the DTE; anything typed or edited goes through it.
        /// </summary>
        private bool generatedUnchanged;

        /// <summary>
        /// The user's own answer to "is the typed password a random string?", or null to go by
        /// <see cref="SecretShape.LooksRandom"/>. Decides which kind of decoys protect it.
        /// </summary>
        private bool? randomOverride;

        /// <summary>True while the button next to the hint offers a generated replacement rather than the random/human toggle.</summary>
        private bool kindButtonGenerates;

        /// <summary>
        /// Clipboard sequence number right after our copy, so the timer clears only our own
        /// copy (and the app never has to read the clipboard back into a String to compare).
        /// </summary>
        private uint clipboardSequence;

        private bool passwordVisible;
        private bool loadingDetails;
        private bool suppressSelection;
        private DateTime? lastSaved;

        public Form1() : base(true, true)
        {
            InitializeComponent();
            WireEvents();
            ShowStart();
        }

        private void WireEvents()
        {
            cmdNew.Click += delegate { NewVault(); };
            cmdOpen.Click += delegate { OpenVault(null); };
            cmdSaveAs.Click += delegate { SaveVaultAs(); };
            cmdLock.Click += delegate { LockVault(); };

            startNew.Click += delegate { NewVault(); };
            startOpen.Click += delegate { OpenVault(null); };
            startRecent.Click += delegate { OpenVault(VaultFile.RecentPath); };

            categoryList.SelectedIndexChanged += CategorySelected;
            categoryList.DoubleClick += delegate { RenameCategory(); };
            categoryList.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F2) { RenameCategory(); e.Handled = true; }
                else if (e.KeyCode == Keys.Delete) { DeleteCategory(); e.Handled = true; }
            };
            entryList.SelectedIndexChanged += EntrySelected;
            entryList.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete) { DeleteEntry(); e.Handled = true; }
            };

            catAdd.Click += delegate { AddCategory(); };
            catRename.Click += delegate { RenameCategory(); };
            catDelete.Click += delegate { DeleteCategory(); };
            entryAdd.Click += delegate { AddEntry(); };
            entryDelete.Click += delegate { DeleteEntry(); };

            EventHandler changed = delegate { if (!loadingDetails) UpdateDetailButtons(); };
            titleField.Box.TextChanged += changed;
            usernameField.Box.TextChanged += changed;
            notesField.Box.TextChanged += changed;
            passwordField.SecretChanged += delegate
            {
                if (loadingDetails) return;
                revealedUnchanged = false;
                generatedUnchanged = false;
                UpdatePasswordBox();
                UpdateDetailButtons();
                UpdateProtectionHint();
            };
            cmdSettings.Click += delegate { OpenSettings(); };

            pwShow.Click += delegate { TogglePasswordVisible(); };
            pwGenerate.Click += delegate { GenerateIntoField(); };
            pwCopy.Click += delegate { CopyPassword(); };
            pwKind.Click += delegate
            {
                if (kindButtonGenerates) GenerateIntoField();
                else ToggleKind();
            };
            saveEntry.Click += delegate { SaveEntry(); };
            revertEntry.Click += delegate { ShowEntry(currentEntry); };

            clipboardTimer.Tick += delegate { ClearOwnClipboard(); };
        }

        // ================================================================ pages ===

        private void ShowStart()
        {
            vault = null;
            currentCategory = null;
            currentEntry = null;
            lastSaved = null;

            vaultPage.Visible = false;
            startPage.Visible = true;

            string recent = VaultFile.RecentPath;
            bool hasRecent = recent != null && File.Exists(recent);
            startRecent.Visible = hasRecent;
            if (hasRecent)
            {
                startRecent.Text = "Open recent:  " + Path.GetFileName(recent);
                tips.SetToolTip(startRecent, recent);
            }
            CenterStart();

            cmdSaveAs.Enabled = false;
            cmdLock.Enabled = false;
            Text = "Quantum Pass";
            UpdateStatus();
        }

        private void ShowVault()
        {
            startPage.Visible = false;
            vaultPage.Visible = true;
            cmdSaveAs.Enabled = true;
            cmdLock.Enabled = true;
            Text = "Quantum Pass  —  " + Path.GetFileName(vault.Path);

            currentCategory = null;
            currentEntry = null;
            FillCategories(vault.Categories.Count > 0 ? vault.Categories[0] : null);
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            if (vault == null)
            {
                statusLeft.Text = "No vault open";
                statusRight.Text = "LibRincewind RW7  ·  Argon2id  ·  honey encoding  ·  " + AppSettings.Current.RngLabel;
                return;
            }
            int entries = vault.EntryCount;
            statusLeft.Text = vault.Path + "   ·   " +
                              vault.Categories.Count + (vault.Categories.Count == 1 ? " category, " : " categories, ") +
                              entries + (entries == 1 ? " entry" : " entries");
            statusRight.Text = lastSaved.HasValue ? "Saved " + lastSaved.Value.ToString("HH:mm:ss") : "";
        }

        // =============================================================== vaults ===

        private void NewVault()
        {
            if (!ConfirmLeaveEntry()) return;

            string path;
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = "Create a vault";
                d.Filter = VaultFile.Filter;
                d.DefaultExt = VaultFile.Extension;
                d.FileName = "Passwords." + VaultFile.Extension;
                d.OverwritePrompt = true;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                path = d.FileName;
            }

            if (!TakeMasterPassword(Path.GetFileName(path), true)) return;

            Vault v = new Vault();
            v.Path = Path.GetFullPath(path);
            VaultCategory general = new VaultCategory();
            general.Name = "General";
            v.Categories.Add(general);
            vault = v;

            if (!PersistVault())
            {
                Forget();
                ShowStart();
                return;
            }
            VaultFile.RecentPath = vault.Path;
            ShowVault();
            WarmUpCipher();
        }

        private void OpenVault(string path)
        {
            if (!ConfirmLeaveEntry()) return;

            if (path == null)
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Title = "Open a vault";
                    d.Filter = VaultFile.Filter;
                    d.CheckFileExists = true;
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    path = d.FileName;
                }
            }

            Vault loaded;
            try
            {
                loaded = VaultFile.Load(path);
            }
            catch (Exception ex)
            {
                MetroDialogs.Error(this, "Could not open the vault", ex.Message);
                return;
            }

            if (!TakeMasterPassword(Path.GetFileName(path), false)) return;
            vault = loaded;
            lastSaved = null;
            VaultFile.RecentPath = vault.Path;
            ShowVault();
            WarmUpCipher();
        }

        private void SaveVaultAs()
        {
            if (vault == null || !ConfirmLeaveEntry()) return;

            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = "Save the vault as";
                d.Filter = VaultFile.Filter;
                d.DefaultExt = VaultFile.Extension;
                d.FileName = Path.GetFileName(vault.Path);
                d.InitialDirectory = Path.GetDirectoryName(vault.Path);
                d.OverwritePrompt = true;
                if (d.ShowDialog(this) != DialogResult.OK) return;

                string previous = vault.Path;
                vault.Path = Path.GetFullPath(d.FileName);
                if (!PersistVault())
                {
                    vault.Path = previous;
                    return;
                }
            }
            VaultFile.RecentPath = vault.Path;
            Text = "Quantum Pass  —  " + Path.GetFileName(vault.Path);
            UpdateStatus();
        }

        private void LockVault()
        {
            if (vault == null || !ConfirmLeaveEntry()) return;
            Forget();
            ShowStart();
        }

        /// <summary>Drops the master password and every key derived from it.</summary>
        private void Forget()
        {
            Globals.ClearMasterPass();
            CRincewind.ClearKeyCache();
        }

        /// <summary>Asks for the master password and keeps it; false if cancelled.</summary>
        private bool TakeMasterPassword(string vaultName, bool create)
        {
            char[] master = MetroDialogs.AskMasterPassword(this, vaultName, create);
            if (master == null) return false;
            try
            {
                Forget();
                Globals.SetMasterPassword(master);
            }
            finally
            {
                SecretMemory.Free(master);
            }
            return true;
        }

        /// <summary>
        /// Builds the cipher, which draws from the configured random number source once. If a
        /// hardware or quantum source does not answer, the user chooses: switch to the OS
        /// CSPRNG, or keep the setting and get an error on every save until it is back. Nothing
        /// switches behind their back.
        /// </summary>
        private void WarmUpCipher()
        {
            Cursor previous = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                VaultCrypto.WarmUp();
                return;
            }
            catch (Exception ex)
            {
                VaultCrypto.Reset();
                Cursor = previous;
                AppSettings settings = AppSettings.Current;
                if (settings.Rng == RngSource.System)
                {
                    MetroDialogs.Error(this, "Encryption is not available", ex.Message);
                    return;
                }

                int answer = MetroDialogs.Ask(this, "Random number source unavailable",
                    "The " + settings.RngLabel + " did not work:\r\n" + ex.Message + "\r\n\r\n" +
                    "Salts, nonces and generated passwords come from it, so nothing can be saved " +
                    "without it. Switch to the operating system CSPRNG? You can change this again " +
                    "under Settings.",
                    Tone.Warning, "Use OS CSPRNG", "Keep setting");
                if (answer != 0) return;

                AppSettings fallback = settings.Clone();
                fallback.Rng = RngSource.System;
                ApplySettings(fallback);
            }
            finally
            {
                Cursor = previous;
            }
        }

        private void OpenSettings()
        {
            AppSettings chosen = MetroDialogs.AskSettings(this, AppSettings.Current.Clone());
            if (chosen == null) return;

            // Try the source before taking it: a mistyped COM port should be found now, not on
            // the next save.
            Cursor previous = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                VaultCrypto.Reset();
                VaultCrypto.CreateCipher(chosen);
            }
            catch (Exception ex)
            {
                VaultCrypto.Reset();
                AppSettings.Current.ApplyToPlugins();
                Cursor = previous;
                MetroDialogs.Error(this, "Random number source not working",
                    "The settings were not changed.\r\n\r\n" + ex.Message);
                return;
            }
            finally
            {
                Cursor = previous;
            }
            ApplySettings(chosen);
        }

        private void ApplySettings(AppSettings settings)
        {
            try
            {
                settings.Save(AppSettings.DefaultPath);
            }
            catch (Exception ex)
            {
                MetroDialogs.Error(this, "Could not save the settings",
                    "They apply until Quantum Pass is closed.\r\n\r\n" + ex.Message);
            }
            AppSettings.Current = settings;
            VaultCrypto.Reset();
            if (vault != null)
            {
                try { VaultCrypto.WarmUp(); }
                catch (Exception ex) { MetroDialogs.Error(this, "Encryption is not available", ex.Message); }
            }
            UpdateStatus();
        }

        /// <summary>Writes the vault file. Every change is saved straight away.</summary>
        private bool PersistVault()
        {
            if (vault == null) return false;
            Cursor previous = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                VaultFile.Save(vault, vault.Path);
                lastSaved = DateTime.Now;
                return true;
            }
            catch (Exception ex)
            {
                MetroDialogs.Error(this, "Could not save the vault", ex.Message);
                return false;
            }
            finally
            {
                Cursor = previous;
                UpdateStatus();
            }
        }

        // =========================================================== categories ===

        private void FillCategories(VaultCategory select)
        {
            suppressSelection = true;
            try
            {
                categoryList.BeginUpdate();
                categoryList.Items.Clear();
                foreach (VaultCategory c in vault.Categories) categoryList.Items.Add(c);
                categoryList.EndUpdate();
                if (select != null) categoryList.SelectedItem = select;
            }
            finally
            {
                suppressSelection = false;
            }
            currentCategory = select;
            FillEntries(null);
        }

        private void CategorySelected(object sender, EventArgs e)
        {
            if (suppressSelection) return;
            VaultCategory picked = categoryList.SelectedItem as VaultCategory;
            if (picked == currentCategory) return;

            if (!ConfirmLeaveEntry())
            {
                Reselect(categoryList, currentCategory);
                return;
            }
            currentCategory = picked;
            FillEntries(null);
        }

        private string CheckCategoryName(string name, VaultCategory except)
        {
            if (name.Length == 0) return "Enter a name.";
            foreach (VaultCategory c in vault.Categories)
                if (c != except && string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase))
                    return "A category with this name already exists.";
            return null;
        }

        private void AddCategory()
        {
            if (vault == null || !ConfirmLeaveEntry()) return;

            string name = MetroDialogs.Prompt(this, "New category", "For example Work, Banking or Social.",
                                              "", n => CheckCategoryName(n, null));
            if (name == null) return;

            VaultCategory c = new VaultCategory();
            c.Name = name;
            vault.Categories.Add(c);
            PersistVault();
            FillCategories(c);
        }

        private void RenameCategory()
        {
            VaultCategory c = currentCategory;
            if (vault == null || c == null) return;

            string name = MetroDialogs.Prompt(this, "Rename category", null, c.Name, n => CheckCategoryName(n, c));
            if (name == null || name == c.Name) return;

            c.Name = name;
            PersistVault();
            suppressSelection = true;
            try { categoryList.RefreshAt(categoryList.Items.IndexOf(c)); }
            finally { suppressSelection = false; }
        }

        private void DeleteCategory()
        {
            VaultCategory c = currentCategory;
            if (vault == null || c == null) return;

            string message = c.Entries.Count == 0
                ? "The category is empty."
                : "This also deletes its " + c.Entries.Count + (c.Entries.Count == 1 ? " entry" : " entries") +
                  ". Their stored passwords are lost for good.";
            if (MetroDialogs.Ask(this, "Delete “" + c.Name + "”?", message, Tone.Danger, "Delete", "Cancel") != 0)
                return;

            int index = vault.Categories.IndexOf(c);
            vault.Categories.Remove(c);
            currentEntry = null;          // anything unsaved in it went with it
            PersistVault();
            FillCategories(vault.Categories.Count == 0 ? null
                         : vault.Categories[Math.Min(index, vault.Categories.Count - 1)]);
        }

        // ============================================================== entries ===

        private void FillEntries(VaultEntry select)
        {
            suppressSelection = true;
            try
            {
                entryList.BeginUpdate();
                entryList.Items.Clear();
                if (currentCategory != null)
                    foreach (VaultEntry e in currentCategory.Entries) entryList.Items.Add(e);
                entryList.EndUpdate();
                if (select != null) entryList.SelectedItem = select;
            }
            finally
            {
                suppressSelection = false;
            }
            ShowEntry(select);
        }

        private void EntrySelected(object sender, EventArgs e)
        {
            if (suppressSelection) return;
            VaultEntry picked = entryList.SelectedItem as VaultEntry;
            if (picked == currentEntry) return;

            if (!ConfirmLeaveEntry())
            {
                Reselect(entryList, currentEntry);
                return;
            }
            ShowEntry(picked);
        }

        private void AddEntry()
        {
            if (vault == null || currentCategory == null || !ConfirmLeaveEntry()) return;

            string title = MetroDialogs.Prompt(this, "New entry", "The website or app this login is for.", "",
                                               t => t.Length == 0 ? "Enter a title." : null);
            if (title == null) return;

            VaultEntry entry = new VaultEntry();
            entry.Title = title;
            currentCategory.Entries.Add(entry);
            PersistVault();
            FillEntries(entry);
            usernameField.Box.Focus();
        }

        private void DeleteEntry()
        {
            VaultEntry entry = currentEntry;
            if (vault == null || currentCategory == null || entry == null) return;

            if (MetroDialogs.Ask(this, "Delete “" + entry.Title + "”?",
                    "Its stored password is lost for good.", Tone.Danger, "Delete", "Cancel") != 0)
                return;

            int index = currentCategory.Entries.IndexOf(entry);
            currentCategory.Entries.Remove(entry);
            currentEntry = null;
            PersistVault();
            FillEntries(currentCategory.Entries.Count == 0 ? null
                      : currentCategory.Entries[Math.Min(index, currentCategory.Entries.Count - 1)]);
        }

        private void Reselect(ListBox list, object item)
        {
            suppressSelection = true;
            try
            {
                if (item == null) list.SelectedIndex = -1;
                else list.SelectedItem = item;
            }
            finally
            {
                suppressSelection = false;
            }
        }

        // ============================================================== details ===

        private void ShowEntry(VaultEntry entry)
        {
            currentEntry = entry;
            generatedUnchanged = false;
            randomOverride = null;
            revealedUnchanged = false;
            passwordVisible = false;

            catRename.Enabled = catDelete.Enabled = currentCategory != null;
            entryAdd.Enabled = currentCategory != null;
            entryDelete.Enabled = entry != null;

            detailsContent.Visible = entry != null;
            detailsEmpty.Visible = entry == null;
            if (entry == null)
            {
                detailsEmpty.Text =
                    vault == null ? ""
                    : vault.Categories.Count == 0 ? "Create a category to get started."
                    : currentCategory == null ? "Select a category."
                    : currentCategory.Entries.Count == 0 ? "No entries yet.\r\nCreate one with + above the list."
                    : "Select an entry.";
                return;
            }

            loadingDetails = true;
            try
            {
                detailsHeading.Text = entry.Title;
                titleField.Text = entry.Title;
                usernameField.Text = entry.Username;
                notesField.Text = entry.Notes;
                passwordField.ClearSecret();
            }
            finally
            {
                loadingDetails = false;
            }
            UpdatePasswordBox();
            UpdateProtectionHint();
            UpdateDetailButtons();
        }

        private bool PasswordEdited
        {
            get { return passwordField.Length > 0 && !revealedUnchanged; }
        }

        private bool DetailsDirty
        {
            get
            {
                if (currentEntry == null) return false;
                return titleField.Text != currentEntry.Title
                    || usernameField.Text != currentEntry.Username
                    || notesField.Text != currentEntry.Notes
                    || PasswordEdited;
            }
        }

        private void UpdateDetailButtons()
        {
            bool dirty = DetailsDirty;
            saveEntry.Enabled = dirty;
            revertEntry.Enabled = dirty;
        }

        /// <summary>
        /// Asks what to do with unsaved edits before the details show something else. Returns
        /// false if the user wants to stay.
        /// </summary>
        private bool ConfirmLeaveEntry()
        {
            if (!DetailsDirty) return true;

            int choice = MetroDialogs.Ask(this, "Unsaved changes",
                "Save the changes to “" + currentEntry.Title + "”?",
                Tone.Normal, "Save", "Discard", "Cancel");
            if (choice == 0) return SaveEntry();
            if (choice == 1)
            {
                ShowEntry(currentEntry);   // back to the stored state, so nobody asks twice
                return true;
            }
            return false;
        }

        private bool SaveEntry()
        {
            VaultEntry entry = currentEntry;
            if (entry == null || vault == null) return true;

            string title = titleField.Text.Trim();
            if (title.Length == 0)
            {
                MetroDialogs.Error(this, "Title missing", "Every entry needs a title.");
                titleField.Box.Focus();
                return false;
            }

            if (PasswordEdited)
            {
                // A pinned buffer, wiped in the finally block below; the box itself keeps the
                // password encrypted in memory.
                char[] pw = passwordField.ToChars();
                try
                {
                    // LibRincewind's ciphertext is drawn from the same 95 printable ASCII
                    // characters as its plaintext, and it takes nothing else. The box accepts
                    // nothing else either; this is the last line of defence.
                    if (!CRincewind.IsSupported(pw))
                    {
                        MetroDialogs.Error(this, "Unsupported characters",
                            "Passwords may only use printable ASCII (space to ~).\r\n\r\n" +
                            "Encoding anything else would add redundancy to the stored record, and " +
                            "redundancy is the key check this vault exists to avoid.");
                        return false;
                    }

                    SecretEncoding encoding;
                    string alphabet = "";
                    if (generatedUnchanged)
                    {
                        // Uniform over all 95 printable characters, like every wrong decryption.
                        encoding = SecretEncoding.Plain;
                    }
                    else
                    {
                        bool random = TypedLooksRandom(pw);
                        encoding = VaultCrypto.EncodingFor(pw, random, out alphabet);
                        if (!random && encoding != SecretEncoding.Dte)
                        {
                            // Over PasswordDte.MaxRawLength characters the DTE cannot carry it.
                            // Its decoys will be random strings, and among those a human-chosen
                            // password is recognisable — which identifies the master password.
                            int answer = MetroDialogs.Ask(this, "No human-looking decoys",
                                "This password is longer than " + PasswordDte.MaxRawLength + " characters, " +
                                "too long for human-looking decoys. A wrong master password will show a " +
                                "random string instead.\r\n\r\nIf this password is not itself random, an " +
                                "attacker trying master passwords could recognise the right one from this " +
                                "entry, and with it read every other entry in the vault.",
                                Tone.Warning, "Cancel", "Store anyway");
                            if (answer != 1) return false;
                        }
                    }

                    Cursor previous = Cursor;
                    try
                    {
                        // One Argon2id pass: a noticeable fraction of a second.
                        Cursor = Cursors.WaitCursor;
                        VaultCrypto.Store(entry, pw, encoding, alphabet);
                    }
                    catch (Exception ex)
                    {
                        // Salts and nonces come from the entropy source, which for a hardware or
                        // quantum RNG can go away between two saves.
                        MetroDialogs.Error(this, "Could not store the password", ex.Message);
                        return false;
                    }
                    finally
                    {
                        Cursor = previous;
                    }
                }
                finally
                {
                    SecretMemory.Free(pw);
                }
                generatedUnchanged = false;
                randomOverride = null;
                revealedUnchanged = true;   // the box now matches what is stored
            }

            entry.Title = title;
            entry.Username = usernameField.Text;
            entry.Notes = notesField.Text;
            bool saved = PersistVault();

            loadingDetails = true;
            try
            {
                titleField.Text = title;
                detailsHeading.Text = title;
                if (!passwordVisible)
                {
                    passwordField.ClearSecret();
                    revealedUnchanged = false;
                }
            }
            finally
            {
                loadingDetails = false;
            }

            suppressSelection = true;
            try { entryList.RefreshAt(entryList.Items.IndexOf(entry)); }
            finally { suppressSelection = false; }

            UpdatePasswordBox();
            UpdateProtectionHint();
            UpdateDetailButtons();
            return saved;
        }

        // ============================================================= password ===

        private void UpdatePasswordBox()
        {
            passwordField.Masked = !passwordVisible;
            pwShow.Glyph = passwordVisible ? Theme.GlyphHide : Theme.GlyphView;
            tips.SetToolTip(pwShow, passwordVisible ? "Hide password" : "Show password");
            pwCopy.Enabled = currentEntry != null && (currentEntry.HasPassword || passwordField.Length > 0);
            passwordField.Cue = currentEntry != null && currentEntry.HasPassword
                ? "Stored — type here to replace it"
                : "No password yet — type or generate one";
        }

        private bool TypedLooksRandom(char[] pw)
        {
            return randomOverride ?? SecretShape.LooksRandom(pw);
        }

        /// <summary>Flips the random / human-chosen call for the typed password.</summary>
        private void ToggleKind()
        {
            if (passwordField.Length == 0) return;
            char[] pw = passwordField.ToChars();
            try { randomOverride = !TypedLooksRandom(pw); }
            finally { SecretMemory.Free(pw); }
            UpdateProtectionHint();
        }

        private static string AlphabetLabel(string alphabet)
        {
            switch (alphabet)
            {
                case UniformDte.Digits: return "digits";
                case UniformDte.HexLower: return "hex 0-9a-f";
                case UniformDte.HexUpper: return "hex 0-9A-F";
                case UniformDte.Lower: return "a-z";
                case UniformDte.Upper: return "A-Z";
                case UniformDte.LowerDigits: return "a-z 0-9";
                case UniformDte.UpperDigits: return "A-Z 0-9";
                case UniformDte.Letters: return "letters";
                case UniformDte.Alnum: return "letters and digits";
                case UniformDte.Base64Url: return "base64url";
                default: return "all printable";
            }
        }

        /// <summary>
        /// Says how the password is (or will be) stored, i.e. what a wrong master password shows
        /// instead. That must match what the password really is, so for a typed password the
        /// row also offers to correct the guess.
        /// </summary>
        private void UpdateProtectionHint()
        {
            char[] pw = passwordField.ToChars();
            try { UpdateProtectionHint(pw); }
            finally { SecretMemory.Free(pw); }
        }

        private void UpdateProtectionHint(char[] pw)
        {
            string text;
            Color color = Theme.TextMuted;
            bool offerToggle = false;
            bool offerReplace = false;

            if (currentEntry == null)
            {
                text = "";
            }
            else if (PasswordEdited)
            {
                if (generatedUnchanged)
                {
                    text = "Generated: uniformly random, stored as is. Wrong master passwords show " +
                           "random strings just like it.";
                    color = Theme.Success;
                }
                else if (!CRincewind.IsSupported(pw))
                {
                    text = "Only printable ASCII (space to ~) can be stored.";
                    color = Theme.Danger;
                }
                else
                {
                    offerToggle = true;
                    bool random = TypedLooksRandom(pw);
                    string how = randomOverride.HasValue ? "Marked as " : "Detected as ";
                    string alphabet;
                    SecretEncoding encoding = VaultCrypto.EncodingFor(pw, random, out alphabet);

                    if (!random && encoding != SecretEncoding.Dte)
                    {
                        text = "Human-chosen but longer than " + PasswordDte.MaxRawLength +
                               " characters: no human-looking decoys possible.";
                        color = Theme.Warning;
                    }
                    else if (!random)
                    {
                        text = how + "human-chosen: the file will show that. A generated one would not.";
                        color = Theme.Warning;
                    }
                    else
                    {
                        text = how + "random (" + pw.Length + " × " + AlphabetLabel(alphabet) +
                               "): decoys are random strings of that kind.";
                    }
                }
            }
            else if (!currentEntry.HasPassword)
            {
                text = "No password stored.";
            }
            else if (StoredAsHuman(currentEntry))
            {
                // The master password stays hidden, but the file says in clear that this one is
                // human-chosen: it tells an attacker where guessing at the service pays off.
                text = "Human-chosen, visible in the file. Better use a generated one.";
                color = Theme.Warning;
                offerReplace = true;
            }
            else if (currentEntry.Encoding == SecretEncoding.Dte)
            {
                text = "Stored as human-chosen: decoys are other plausible passwords.";
            }
            else if (currentEntry.Encoding == SecretEncoding.Uniform)
            {
                text = "Stored as random (" + currentEntry.Length + " × " + AlphabetLabel(currentEntry.Alphabet) +
                       "): decoys are random strings of that kind.";
            }
            else
            {
                text = "Stored as generated (all printable): decoys are random strings of the same length.";
            }

            protectionHint.Text = text;
            protectionHint.ForeColor = color;
            tips.SetToolTip(protectionHint, offerReplace
                ? "The master password stays hidden: wrong ones show other plausible passwords. But the " +
                  "vault file records in clear that this password is human-chosen, which tells an " +
                  "attacker that guessing it at the service may pay off. A generated password reveals " +
                  "nothing but its length."
                : text);

            kindButtonGenerates = offerReplace;
            pwKind.Visible = offerToggle || offerReplace;
            if (offerReplace)
            {
                pwKind.Text = "Replace with generated";
                pwKind.Width = pwKind.PreferredWidth();
            }
            else if (offerToggle)
            {
                pwKind.Text = TypedLooksRandom(pw) ? "Treat as human-chosen" : "Treat as random";
                pwKind.Width = pwKind.PreferredWidth();
            }
        }

        /// <summary>
        /// True if the vault file says in clear that the entry's password is human-chosen.
        /// Format version 1 recorded only "typed in" (dte without shape); that is counted too.
        /// </summary>
        private static bool StoredAsHuman(VaultEntry entry)
        {
            if (entry == null || !entry.HasPassword) return false;
            if (entry.Shape == "human") return true;
            return entry.Encoding == SecretEncoding.Dte && entry.Shape.Length == 0;
        }

        /// <summary>Decrypts the current entry's password into a pinned buffer the caller frees.</summary>
        private bool TryReveal(out char[] password)
        {
            password = null;
            Cursor previous = Cursor;
            try
            {
                Cursor = Cursors.WaitCursor;
                password = VaultCrypto.Reveal(currentEntry);
                return true;
            }
            catch (Exception ex)
            {
                MetroDialogs.Error(this, "Could not read the password", ex.Message);
                return false;
            }
            finally
            {
                Cursor = previous;
            }
        }

        /// <summary>
        /// Shows or hides the password. Revealing costs one Argon2id pass, so it happens on
        /// demand rather than on every selection change.
        /// </summary>
        private void TogglePasswordVisible()
        {
            if (currentEntry == null) return;

            if (passwordVisible)
            {
                passwordVisible = false;
                if (revealedUnchanged)
                {
                    // Nothing was edited: drop the plain copy instead of keeping it hidden.
                    loadingDetails = true;
                    try { passwordField.ClearSecret(); }
                    finally { loadingDetails = false; }
                    revealedUnchanged = false;
                }
                UpdatePasswordBox();
                UpdateDetailButtons();
                return;
            }

            if (passwordField.Length == 0 && currentEntry.HasPassword)
            {
                char[] pw;
                if (!TryReveal(out pw)) return;
                loadingDetails = true;
                try { passwordField.SetChars(pw); }
                finally
                {
                    loadingDetails = false;
                    SecretMemory.Free(pw);
                }
                revealedUnchanged = true;
            }
            passwordVisible = true;
            UpdatePasswordBox();
            UpdateDetailButtons();
        }

        private void GenerateIntoField()
        {
            if (currentEntry == null) return;
            const int MinLength = 12;
            const int MaxLength = 256;

            string answer = MetroDialogs.Prompt(this, "Generate password",
                "Length in characters (" + MinLength + " to " + MaxLength + "). Generated passwords use " +
                "all 95 printable characters, exactly like what a wrong master password produces, so " +
                "they need no decoy encoding.",
                "20",
                s =>
                {
                    int n;
                    return int.TryParse(s, out n) && n >= MinLength && n <= MaxLength
                        ? null
                        : "Enter a whole number between " + MinLength + " and " + MaxLength + ".";
                });
            if (answer == null) return;

            char[] pw;
            try
            {
                pw = VaultCrypto.GeneratePassword(int.Parse(answer));
            }
            catch (Exception ex)
            {
                MetroDialogs.Error(this, "Could not generate a password", ex.Message);
                return;
            }

            loadingDetails = true;
            try { passwordField.SetChars(pw); }
            finally
            {
                loadingDetails = false;
                SecretMemory.Free(pw);
            }
            generatedUnchanged = true;
            revealedUnchanged = false;
            randomOverride = null;
            passwordVisible = true;   // a new password has to be reviewable before it is saved
            UpdatePasswordBox();
            UpdateProtectionHint();
            UpdateDetailButtons();
        }

        private void CopyPassword()
        {
            if (currentEntry == null) return;

            // Clearing after 7 seconds is not enough on its own: since Windows 10 1809 the
            // clipboard history (Win+V) and the cloud clipboard keep their own copies.
            // NativeClipboard marks the data with the documented opt-outs, and copies it from a
            // wiped buffer straight into clipboard memory — WinForms' Clipboard would need a String.
            uint sequence;
            try
            {
                if (passwordField.Length > 0)
                {
                    sequence = passwordField.CopyToClipboard(Handle);
                }
                else
                {
                    if (!currentEntry.HasPassword) return;
                    char[] pw;
                    if (!TryReveal(out pw)) return;
                    try { sequence = NativeClipboard.SetSecret(Handle, pw); }
                    finally { SecretMemory.Free(pw); }
                }
            }
            catch (Exception ex)
            {
                // Another process can hold the clipboard open and make this fail.
                MetroDialogs.Error(this, "Could not copy to the clipboard", ex.Message);
                return;
            }

            clipboardSequence = sequence;
            clipboardTimer.Stop();
            clipboardTimer.Start();
            statusRight.Text = "Password copied — the clipboard clears in 7 seconds";
        }

        /// <summary>
        /// Clears the clipboard, but only if nothing has been put on it since our copy. The
        /// sequence number says so without reading the clipboard back.
        /// </summary>
        private void ClearOwnClipboard()
        {
            clipboardTimer.Stop();
            if (clipboardSequence != 0 && IsHandleCreated)
                NativeClipboard.ClearIfUnchanged(Handle, clipboardSequence);
            clipboardSequence = 0;
            UpdateStatus();
        }

        // ============================================================ keyboard ===

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.S:
                    if (DetailsDirty) SaveEntry();
                    return true;
                case Keys.Control | Keys.O:
                    OpenVault(null);
                    return true;
                case Keys.Control | Keys.Shift | Keys.N:
                    NewVault();
                    return true;
                case Keys.Control | Keys.N:
                    if (vault != null) AddEntry(); else NewVault();
                    return true;
                case Keys.Control | Keys.L:
                    LockVault();
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ============================================================ lifetime ===

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (vault != null && !ConfirmLeaveEntry())
                e.Cancel = true;
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            // The master password would otherwise stay in the SecureString until the process
            // image is torn down, and any derived key in the library's cache.
            ClearOwnClipboard();
            Forget();
            base.OnFormClosed(e);
        }
    }
}
