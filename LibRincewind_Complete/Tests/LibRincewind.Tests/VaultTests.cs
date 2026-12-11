using LibRincewind_4._7._2;
using Quantum_Pass_Password_Manager;
using System;
using System.IO;

namespace LibRincewind.Tests
{
    // Nested in Harness so the checks can call Check, C and S unqualified without
    // "using static", which the C# 5 compiler of the in-memory test run does not know.
    internal static partial class Harness
    {
        /// <summary>Quantum Pass: the vault file, VaultCrypto and the settings.</summary>
        internal static class VaultTests
        {
            private static string dir;

            private static string Dir
            {
                get
                {
                    if (dir == null)
                    {
                        dir = Path.Combine(Path.GetTempPath(), "LibRincewind.Tests-" + Guid.NewGuid().ToString("N"));
                        Directory.CreateDirectory(dir);
                    }
                    return dir;
                }
            }

            private static void Setup(string master)
            {
                // Never the user's own settings file: the tests run on the OS CSPRNG.
                AppSettings.Current = new AppSettings();
                VaultCrypto.Reset();
                if (!ChaCha20Available)
                {
                    // Same construction with the built-in AES-CTR core instead of the plugin.
                    typeof(VaultCrypto).GetField("cipher", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                        .SetValue(null, new CRincewind("", "", 12));
                }
                char[] m = C(master);
                Globals.SetMasterPassword(m);
                SecretMemory.Free(m);
            }

            private static void Store(VaultEntry e, string value, SecretEncoding enc, string alphabet)
            {
                char[] v = C(value);
                try { VaultCrypto.Store(e, v, enc, alphabet); }
                finally { SecretMemory.Free(v); }
            }

            private static string Reveal(VaultEntry e) { return S(VaultCrypto.Reveal(e)); }

            private static VaultEntry Entry(string title)
            {
                VaultEntry e = new VaultEntry();
                e.Title = title;
                e.Username = "user";
                e.Notes = "";
                return e;
            }

            // ------------------------------------------------------------------- format --

            public static void FileFormat()
            {
                Setup("correct horse battery staple");
                string path = Path.Combine(Dir, "test.qpv");

                Vault v = new Vault();
                v.Path = path;
                VaultCategory work = new VaultCategory();
                work.Name = "Work";
                v.Categories.Add(work);
                VaultEntry human = Entry("GitHub");
                human.Notes = "Line one\r\nLine two äöü";
                Store(human, "dragon2011", SecretEncoding.Dte, "");
                VaultEntry generated = Entry("Bank");
                string gen = S(VaultCrypto.GeneratePassword(24));
                Store(generated, gen, SecretEncoding.Plain, "");
                VaultEntry token = Entry("API");
                Store(token, "3f2a9c0e7b1d4f6a8c2e0b9d7f5a3c1e", SecretEncoding.Uniform, UniformDte.HexLower);
                work.Entries.Add(human);
                work.Entries.Add(generated);
                work.Entries.Add(token);

                VaultFile.Save(v, path);
                VaultFile.Save(v, path);
                Check(File.Exists(path) && File.Exists(path + ".bak") && !File.Exists(path + ".tmp"),
                      "save writes the file, keeps a .bak, leaves no temp file");

                string xml = File.ReadAllText(path);
                Check(!xml.Contains("dragon2011") && !xml.Contains(gen) && !xml.Contains("3f2a9c0e7b1d"),
                      "no password in clear in the file");
                Check(xml.Contains("version=\"2\"") && xml.Contains("RW7."), "format version 2 with RW7 envelopes");

                Vault w = VaultFile.Load(path);
                VaultEntry l1 = w.Categories[0].Entries[0], l2 = w.Categories[0].Entries[1], l3 = w.Categories[0].Entries[2];
                Check(l1.Notes == human.Notes, "notes round-trip exactly (CRLF, umlauts)");
                Check(l1.Encoding == SecretEncoding.Dte && l1.Shape == "human" && l2.Encoding == SecretEncoding.Plain &&
                      l3.Encoding == SecretEncoding.Uniform && l3.Alphabet == UniformDte.HexLower && l3.Length == 32 && l3.Shape == "random",
                      "encoding, shape, alphabet and length round-trip");
                Check(Reveal(l1) == "dragon2011" && Reveal(l2) == gen && Reveal(l3) == "3f2a9c0e7b1d4f6a8c2e0b9d7f5a3c1e",
                      "all three decrypt after load");

                // Format version 1: dte="true|false", one unconditioned PasswordDte seed.
                string v1 = Path.Combine(Dir, "v1.qpv");
                string seedEnvelope = Globals.UseMasterPassword((a, b) => VaultCrypto.Cipher.encryptString(PasswordDte.Encode(C("dragon2011")), a, b));
                File.WriteAllText(v1, "<QuantumPassVault version=\"1\"><category name=\"Old\">" +
                    "<entry title=\"a\" username=\"\" dte=\"true\"><notes/><password>" + System.Security.SecurityElement.Escape(seedEnvelope) + "</password></entry>" +
                    "<entry title=\"b\" username=\"\" dte=\"false\"><notes/><password>" + System.Security.SecurityElement.Escape(generated.Envelope) + "</password></entry>" +
                    "</category></QuantumPassVault>");
                Vault old = VaultFile.Load(v1);
                Check(old.Categories[0].Entries[0].Encoding == SecretEncoding.Dte && old.Categories[0].Entries[0].Shape == "" &&
                      Reveal(old.Categories[0].Entries[0]) == "dragon2011" && Reveal(old.Categories[0].Entries[1]) == gen,
                      "format version 1 still loads and decrypts");

                File.WriteAllText(path + ".bad", "<html/>");
                Throws<InvalidDataException>(() => VaultFile.Load(path + ".bad"), "foreign XML is refused");
                File.WriteAllText(path + ".bad", xml.Replace("encoding=\"uniform\"", "encoding=\"rot13\""));
                Throws<InvalidDataException>(() => VaultFile.Load(path + ".bad"), "an unknown encoding is refused, not guessed");
            }

            // ------------------------------------------------------------------- crypto --

            public static void Crypto()
            {
                Setup("correct horse battery staple");

                string alphabet;
                Check(VaultCrypto.EncodingFor(C("dragon2011"), false, out alphabet) == SecretEncoding.Dte,
                      "human-chosen -> PasswordDte");
                Check(VaultCrypto.EncodingFor(C("8c2e0b9d7f5a3c1e"), true, out alphabet) == SecretEncoding.Uniform && alphabet == UniformDte.HexLower,
                      "random hex -> UniformDte over hex");

                VaultEntry human = Entry("h"), token = Entry("t"), gen = Entry("g");
                Store(human, "Sommer2024!", SecretEncoding.Dte, "");
                Store(token, "Qm7xT2vR9pLk", SecretEncoding.Uniform, UniformDte.Alnum);
                string generated = S(VaultCrypto.GeneratePassword(16));
                Store(gen, generated, SecretEncoding.Plain, "");

                // Wrong master passwords: no error, and decoys that fit everything the file says.
                int good = 0;
                const int Trials = 12;
                for (int t = 0; t < Trials; t++)
                {
                    Setup("wrong master password " + t);
                    string h = Reveal(human), k = Reveal(token), g = Reveal(gen);
                    bool fits = h != "Sommer2024!" && !SecretShape.LooksRandom(h) &&
                                k != "Qm7xT2vR9pLk" && k.Length == 12 && UniformDte.Smallest(k) == UniformDte.Alnum && SecretShape.LooksRandom(k) &&
                                g != generated && g.Length == 16;
                    if (fits) good++;
                }
                Check(good == Trials, "wrong master passwords: " + good + "/" + Trials + " give decoys consistent with the metadata");

                Setup("correct horse battery staple");
                Check(Reveal(human) == "Sommer2024!" && Reveal(token) == "Qm7xT2vR9pLk" && Reveal(gen) == generated,
                      "the right master password still reads all three");

                // The generator is uniform over all 95 printable characters (chi-square, 94 dof).
                int[] counts = new int[95];
                const int Chars = 95 * 200;
                char[] big = VaultCrypto.GeneratePassword(Chars);
                foreach (char c in big) counts[c - 32]++;
                SecretMemory.Free(big);
                double chi = 0;
                foreach (int c in counts) chi += (c - 200.0) * (c - 200.0) / 200.0;
                // P(chi2 > 141.6 | 94 dof) ~ 0.001
                Check(chi < 141.6, "generated passwords are uniform over the 95 characters (chi2 " + chi.ToString("F1") + ", limit 141.6)");

                Store(human, "", SecretEncoding.Dte, "");
                Check(!human.HasPassword && human.Encoding == SecretEncoding.Plain, "storing an empty password clears the entry");
            }

            // ----------------------------------------------------------------- settings --

            public static void Settings()
            {
                string path = Path.Combine(Dir, "settings.xml");
                Check(AppSettings.Load(path).Rng == RngSource.System, "default is the OS CSPRNG");

                AppSettings s = new AppSettings();
                s.Rng = RngSource.Quantum;
                s.QuantumUrl = "https://example.invalid/qrng?n={num}";
                s.Save(path);
                AppSettings back = AppSettings.Load(path);
                Check(back.Rng == RngSource.Quantum && back.QuantumUrl == s.QuantumUrl && back.RngPluginFile == AppSettings.QuantumPluginFile,
                      "quantum setting round-trips");

                File.WriteAllText(path, "<not xml");
                Check(AppSettings.Load(path).Rng == RngSource.System, "a damaged settings file falls back to the OS CSPRNG");

                // A source that cannot work must fail loudly, never fall back silently.
                AppSettings broken = new AppSettings();
                broken.Rng = RngSource.Hardware;
                broken.HardwarePort = "";
                Throws<Exception>(() => VaultCrypto.CreateCipher(broken), "a hardware RNG without a port throws instead of falling back");
                VaultCrypto.Reset();
                CRincewind.Rng = null;

                try { Directory.Delete(Dir, true); dir = null; }
                catch (IOException) { }   // a virus scanner may still hold a file; it is only a temp folder
            }
        }
    }
}
