using LibRincewind_4._7._2;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Quantum_Pass_Password_Manager
{
    /// <summary>
    /// What the envelope of an entry holds. Public metadata, the same under every candidate
    /// master password, so it is not a key check. See <see cref="VaultCrypto.Store"/>.
    /// </summary>
    internal enum SecretEncoding
    {
        /// <summary>The password itself: uniform over the 95 printable characters (generated).</summary>
        Plain,
        /// <summary>A PasswordDte seed: human-chosen password, decoys look human-chosen.</summary>
        Dte,
        /// <summary>A UniformDte seed: random string over a smaller alphabet, decoys of the same alphabet and length.</summary>
        Uniform
    }

    /// <summary>One stored login.</summary>
    internal sealed class VaultEntry
    {
        public string Title = "";
        public string Username = "";
        public string Notes = "";

        /// <summary>LibRincewind RW6 envelope of the password, or "" when none is stored.</summary>
        public string Envelope = "";

        public SecretEncoding Encoding;

        /// <summary><see cref="SecretEncoding.Uniform"/> only: the UniformDte alphabet name.</summary>
        public string Alphabet = "";

        /// <summary><see cref="SecretEncoding.Uniform"/> only: the password length.</summary>
        public int Length;

        /// <summary>
        /// "random" or "human": what <see cref="SecretShape.LooksRandom"/> said about the real
        /// password. Decoding keeps decoys consistent with it (see ConditionedDte), so it cannot
        /// be used to rule candidates out. "" for plain entries and for format version 1.
        /// </summary>
        public string Shape = "";

        public bool HasPassword { get { return !string.IsNullOrEmpty(Envelope); } }

        public override string ToString() { return Title; }
    }

    internal sealed class VaultCategory
    {
        public string Name = "";
        public readonly List<VaultEntry> Entries = new List<VaultEntry>();

        public override string ToString() { return Name; }
    }

    internal sealed class Vault
    {
        public readonly List<VaultCategory> Categories = new List<VaultCategory>();

        /// <summary>Full path of the vault file.</summary>
        public string Path;

        public int EntryCount
        {
            get
            {
                int n = 0;
                foreach (VaultCategory c in Categories) n += c.Entries.Count;
                return n;
            }
        }
    }

    /// <summary>
    /// Reads and writes the vault file (*.qpv, XML).
    ///
    /// WHAT IS IN THE FILE, AND WHAT IS DELIBERATELY NOT
    /// -------------------------------------------------
    ///  * Passwords: one LibRincewind RW6 envelope each, exactly as CRincewind.encryptString
    ///    produced it, plus what it holds (plain / PasswordDte seed / UniformDte seed with
    ///    alphabet and length).
    ///  * Category names, titles, usernames and notes: in clear. Encrypting them under the
    ///    master password would hand a brute forcer the very thing this vault exists to deny
    ///    it — "Gmail" decrypts to something readable under exactly one candidate, and that
    ///    candidate is the master password. The owner chose plain text over that.
    ///  * No checksum, no MAC, no password verifier, no header inside the envelopes. Each of
    ///    those would succeed under the right master password only, i.e. be a key check.
    ///
    /// Writes are atomic: the new file is written next to the old one and swapped in, and the
    /// previous version is kept as *.qpv.bak. A crash mid-save therefore never leaves a
    /// half-written vault behind — and there is no integrity check that would notice one.
    /// </summary>
    internal static class VaultFile
    {
        public const string Extension = "qpv";
        public const string Filter = "Quantum Pass vault (*.qpv)|*.qpv|All files (*.*)|*.*";

        private const string RootName = "QuantumPassVault";
        // 1: dte="true|false". 2: encoding="plain|dte|uniform" (+ alphabet, length). 1 is still read.
        private const string FormatVersion = "2";
        private const string LegacyVersion = "1";

        public static void Save(Vault vault, string path)
        {
            if (vault == null) throw new ArgumentNullException("vault");
            string full = System.IO.Path.GetFullPath(path);
            string temp = full + ".tmp";

            XmlWriterSettings settings = new XmlWriterSettings();
            settings.Indent = true;
            settings.Encoding = new UTF8Encoding(false);
            // Entitize keeps "\r\n" in notes exactly; XML would otherwise normalise it to "\n".
            settings.NewLineHandling = NewLineHandling.Entitize;

            using (XmlWriter w = XmlWriter.Create(temp, settings))
            {
                w.WriteStartDocument();
                w.WriteComment(
                    " Quantum Pass vault. Passwords are LibRincewind RW6 envelopes. Categories, titles, " +
                    "usernames and notes are NOT encrypted. There is no checksum and no password " +
                    "verifier, on purpose: either would let a brute forcer recognise the master password. ");
                w.WriteStartElement(RootName);
                w.WriteAttributeString("version", FormatVersion);

                foreach (VaultCategory c in vault.Categories)
                {
                    w.WriteStartElement("category");
                    w.WriteAttributeString("name", Clean(c.Name));

                    foreach (VaultEntry e in c.Entries)
                    {
                        w.WriteStartElement("entry");
                        w.WriteAttributeString("title", Clean(e.Title));
                        w.WriteAttributeString("username", Clean(e.Username));
                        w.WriteAttributeString("encoding", EncodingName(e.Encoding));
                        if (e.Encoding != SecretEncoding.Plain && e.Shape.Length > 0)
                            w.WriteAttributeString("shape", e.Shape);
                        if (e.Encoding == SecretEncoding.Uniform)
                        {
                            w.WriteAttributeString("alphabet", e.Alphabet);
                            w.WriteAttributeString("length", e.Length.ToString(CultureInfo.InvariantCulture));
                        }
                        w.WriteElementString("notes", Clean(e.Notes));
                        w.WriteElementString("password", e.Envelope ?? "");
                        w.WriteEndElement();
                    }
                    w.WriteEndElement();
                }
                w.WriteEndElement();
                w.WriteEndDocument();
            }

            SwapIn(temp, full);
            vault.Path = full;
        }

        public static Vault Load(string path)
        {
            string full = System.IO.Path.GetFullPath(path);

            XmlReaderSettings settings = new XmlReaderSettings();
            settings.DtdProcessing = DtdProcessing.Prohibit;   // no entity expansion from a file someone handed us
            settings.XmlResolver = null;
            settings.IgnoreComments = true;

            XDocument doc;
            using (XmlReader r = XmlReader.Create(full, settings))
                doc = XDocument.Load(r);

            XElement root = doc.Root;
            if (root == null || root.Name.LocalName != RootName)
                throw new InvalidDataException("This file is not a Quantum Pass vault.");

            string version = (string)root.Attribute("version");
            if (version != FormatVersion && version != LegacyVersion)
                throw new InvalidDataException(
                    "This vault uses format version " + (version ?? "(none)") +
                    ", which this build of Quantum Pass cannot read.");

            Vault vault = new Vault();
            vault.Path = full;

            foreach (XElement c in root.Elements("category"))
            {
                VaultCategory category = new VaultCategory();
                category.Name = (string)c.Attribute("name") ?? "";

                foreach (XElement e in c.Elements("entry"))
                {
                    VaultEntry entry = new VaultEntry();
                    entry.Title = (string)e.Attribute("title") ?? "";
                    entry.Username = (string)e.Attribute("username") ?? "";
                    entry.Notes = (string)e.Element("notes") ?? "";
                    entry.Envelope = ((string)e.Element("password") ?? "").Trim();
                    if (version == LegacyVersion)
                        entry.Encoding = (string)e.Attribute("dte") == "true" ? SecretEncoding.Dte : SecretEncoding.Plain;
                    else
                        ReadEncoding(e, entry);
                    category.Entries.Add(entry);
                }
                vault.Categories.Add(category);
            }
            return vault;
        }

        private static string EncodingName(SecretEncoding encoding)
        {
            switch (encoding)
            {
                case SecretEncoding.Dte: return "dte";
                case SecretEncoding.Uniform: return "uniform";
                default: return "plain";
            }
        }

        /// <summary>
        /// Reads the encoding attributes. Anything unknown is refused rather than guessed: decoding
        /// with the wrong scheme would silently show a wrong password, and nothing could tell.
        /// </summary>
        private static void ReadEncoding(XElement e, VaultEntry entry)
        {
            string name = (string)e.Attribute("encoding") ?? "plain";
            if (name == "plain") { entry.Encoding = SecretEncoding.Plain; return; }
            if (name != "dte" && name != "uniform")
                throw new InvalidDataException("Entry “" + entry.Title + "” uses an unknown encoding '" + name + "'.");

            string shape = (string)e.Attribute("shape") ?? "";
            if (shape != "random" && shape != "human")
                throw new InvalidDataException("Entry “" + entry.Title + "” has an invalid shape.");
            entry.Shape = shape;
            if (name == "dte") { entry.Encoding = SecretEncoding.Dte; return; }

            string alphabet = (string)e.Attribute("alphabet") ?? "";
            int length;
            if (!UniformDte.IsKnown(alphabet) ||
                !int.TryParse((string)e.Attribute("length"), NumberStyles.None, CultureInfo.InvariantCulture, out length) ||
                length <= 0)
                throw new InvalidDataException("Entry “" + entry.Title + "” has an invalid alphabet or length.");

            entry.Encoding = SecretEncoding.Uniform;
            entry.Alphabet = alphabet;
            entry.Length = length;
        }

        /// <summary>
        /// Replaces <paramref name="target"/> with <paramref name="temp"/>, keeping the old file
        /// as a backup. File.Replace is a single NTFS operation; on file systems that do not
        /// support it the same thing is done in three steps.
        /// </summary>
        private static void SwapIn(string temp, string target)
        {
            string backup = target + ".bak";
            if (!File.Exists(target))
            {
                File.Move(temp, target);
                return;
            }
            try
            {
                File.Replace(temp, target, backup, true);
            }
            catch (PlatformNotSupportedException)
            {
                SwapInManually(temp, target, backup);
            }
            catch (IOException)
            {
                SwapInManually(temp, target, backup);
            }
        }

        private static void SwapInManually(string temp, string target, string backup)
        {
            File.Copy(target, backup, true);
            File.Delete(target);
            File.Move(temp, target);
        }

        /// <summary>Drops characters XML 1.0 cannot carry (control characters, lone surrogates).</summary>
        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    sb.Append(c).Append(s[i + 1]);
                    i++;
                }
                else if (XmlConvert.IsXmlChar(c))
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------- recent file --

        private static string RecentStore
        {
            get
            {
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Quantum Pass", "recent.txt");
            }
        }

        /// <summary>The last vault opened or created, or null. Only the path is remembered.</summary>
        public static string RecentPath
        {
            get
            {
                try
                {
                    if (!File.Exists(RecentStore)) return null;
                    string p = File.ReadAllText(RecentStore, Encoding.UTF8).Trim();
                    return p.Length == 0 ? null : p;
                }
                catch (Exception)
                {
                    return null;   // a missing convenience must never stop the app from starting
                }
            }
            set
            {
                try
                {
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(RecentStore));
                    File.WriteAllText(RecentStore, value ?? "", new UTF8Encoding(false));
                }
                catch (Exception) { }
            }
        }
    }
}
