using LibRincewind_4._7._2;
using System;
using System.IO;
using System.Security.Cryptography;

namespace Quantum_Pass_Password_Manager
{
    /// <summary>
    /// Everything that touches the master password or the cipher.
    ///
    /// No password ever becomes a String here. Plaintexts, decoy seeds and generated passwords
    /// live in pinned buffers from <see cref="SecretMemory"/> (the GC never moves them, so no
    /// stale copy is left behind) and are zeroed with <see cref="SecretMemory.Free"/> as soon
    /// as they are no longer needed. Every char[] this class returns belongs to the caller,
    /// who frees it.
    /// </summary>
    internal static class VaultCrypto
    {
        private const string ChaCha20PluginFile = "LibRincewindPlugin_ChaCha20_4.7.2.dll";

        private static CRincewind cipher;

        /// <summary>
        /// The one cipher instance for the whole process, with the entropy source chosen in the
        /// settings. Building one loads the plugins and draws an IV right away, so a hardware or
        /// quantum RNG that cannot be reached is noticed here.
        /// </summary>
        public static CRincewind Cipher
        {
            get
            {
                if (cipher == null) cipher = CreateCipher(AppSettings.Current);
                return cipher;
            }
        }

        /// <summary>Builds the cipher now, so a broken RNG is reported when the vault opens.</summary>
        public static void WarmUp()
        {
            if (Cipher == null) throw new InvalidOperationException("No cipher available.");
        }

        /// <summary>Drops the cipher, so the next use builds one with the current settings.</summary>
        public static void Reset()
        {
            cipher = null;
            CRincewind.Rng = null;
        }

        /// <summary>
        /// Builds a cipher with <paramref name="settings"/>' entropy source and draws from it
        /// once. Throws if that source does not work; used by the settings dialog to test a
        /// choice before it is saved.
        /// </summary>
        public static CRincewind CreateCipher(AppSettings settings)
        {
            settings.ApplyToPlugins();
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            string rng = settings.RngPluginFile.Length == 0 ? "" : Path.Combine(dir, settings.RngPluginFile);
            if (rng.Length > 0 && !File.Exists(rng))
                throw new FileNotFoundException("The RNG plugin " + settings.RngPluginFile + " is missing next to the program.", rng);

            // CRincewind never substitutes another entropy source behind the caller's back: if
            // the chosen one fails, this throws, and the user decides what to do about it.
            return new CRincewind(Path.Combine(dir, ChaCha20PluginFile), rng, 96 / 8);   // ChaCha20 nonce: 96 bits
        }

        /// <summary>
        /// Decrypts the stored password into a pinned buffer the caller frees.
        ///
        /// A wrong master password does not fail here, and it does not produce noise either: it
        /// produces a decoy of the same kind as the real password — a plausible human password
        /// for a human-chosen one, a random string of the same alphabet and length for a random
        /// one, in both cases consistent with everything the file says about the entry in clear.
        /// Nothing in the vault lets an attacker recognise the right master password, so nothing
        /// here can warn the user either.
        /// </summary>
        public static char[] Reveal(VaultEntry entry)
        {
            if (entry == null || !entry.HasPassword) return SecretMemory.Chars(0);

            string envelope = entry.Envelope;   // ciphertext: public by design

            // The master password reaches the cipher as two pinned halves that are zeroed when
            // the callback returns.
            char[] inner = Globals.UseMasterPassword(
                (half1, half2) => Cipher.decryptChars(envelope, half1, half2));

            if (entry.Encoding == SecretEncoding.Plain) return inner;
            try
            {
                if (entry.Encoding == SecretEncoding.Dte && entry.Shape.Length == 0)
                    return PasswordDte.Decode(inner);   // format version 1: one unconditioned seed
                return Codec(entry.Encoding, entry.Alphabet, entry.Length, entry.Shape).Decode(inner);
            }
            finally
            {
                SecretMemory.Free(inner);
            }
        }

        /// <summary>
        /// Encrypts <paramref name="value"/> into <paramref name="entry"/>. The caller still owns
        /// and frees <paramref name="value"/>.
        ///
        /// The cipher only hides the right master password when the plaintext looks like what a
        /// wrong one decrypts to, so the encoding has to match the kind of secret:
        ///  * <see cref="SecretEncoding.Plain"/>: a password from <see cref="GeneratePassword"/>
        ///    is uniform over all 95 printable characters, and so is every wrong decryption.
        ///    Stored as is; already optimal.
        ///  * <see cref="SecretEncoding.Uniform"/>: a random string the user typed or pasted — a
        ///    hex token, a long number, line noise. Stored as is, its wrong decryptions could hold
        ///    characters the real one never has; through PasswordDte its decoys would look human
        ///    and it would stand out. <see cref="UniformDte"/> makes every wrong decryption a
        ///    random string of the same alphabet and length.
        ///  * <see cref="SecretEncoding.Dte"/>: a human-chosen password. "dragon2011" next to line
        ///    noise is the right key, recognisable on sight. <see cref="PasswordDte"/> makes wrong
        ///    master passwords decode to plausible decoy passwords instead.
        /// The alphabet, the length and the <see cref="SecretShape"/> verdict are stored in clear,
        /// and <see cref="ConditionedDte"/> makes the decoys satisfy them too, so they cannot be
        /// used to rule candidates out either. Get the encoding from <see cref="EncodingFor"/>.
        /// </summary>
        public static void Store(VaultEntry entry, char[] value, SecretEncoding encoding, string alphabet)
        {
            if (entry == null) throw new ArgumentNullException("entry");

            if (value == null || value.Length == 0)
            {
                entry.Envelope = "";
                entry.Encoding = SecretEncoding.Plain;
                entry.Alphabet = "";
                entry.Length = 0;
                entry.Shape = "";
                return;
            }

            string shape = "";
            char[] encoded = null;
            try
            {
                char[] plaintext = value;
                if (encoding != SecretEncoding.Plain)
                {
                    shape = SecretShape.LooksRandom(value) ? "random" : "human";
                    encoded = Codec(encoding, alphabet, value.Length, shape).Encode(value);
                    plaintext = encoded;
                }

                string envelope = Globals.UseMasterPassword(
                    (half1, half2) => Cipher.encryptString(plaintext, half1, half2));

                // Only commit once encryption succeeded, so a failure (the RNG going away
                // mid-save) never leaves the metadata and the envelope out of step.
                entry.Envelope = envelope;
                entry.Encoding = encoding;
                entry.Alphabet = encoding == SecretEncoding.Uniform ? alphabet : "";
                entry.Length = encoding == SecretEncoding.Uniform ? value.Length : 0;
                entry.Shape = shape;
            }
            finally
            {
                SecretMemory.Free(encoded);
            }
        }

        /// <summary>
        /// The encoder for an entry's public metadata. Its predicate is exactly what every real
        /// password with that metadata satisfies: the same <see cref="SecretShape"/> verdict and,
        /// for uniform entries, the same smallest alphabet.
        /// </summary>
        private static ConditionedDte Codec(SecretEncoding encoding, string alphabet, int length, string shape)
        {
            bool random = shape == "random";
            if (encoding == SecretEncoding.Dte)
                return new ConditionedDte(PasswordDte.SeedLength,
                    s => PasswordDte.Decode(s),
                    s => PasswordDte.Encode(s),
                    s => SecretShape.LooksRandom(s) == random);

            if (!UniformDte.IsKnown(alphabet)) throw new InvalidDataException("Unknown alphabet '" + alphabet + "'.");
            return new ConditionedDte(UniformDte.SeedLength(alphabet, length),
                s => UniformDte.Decode(s, alphabet, length),
                s => UniformDte.Encode(s, alphabet),
                s => UniformDte.Smallest(s) == alphabet && SecretShape.LooksRandom(s) == random);
        }

        /// <summary>
        /// How a typed-in <paramref name="value"/> is stored. <paramref name="random"/> says
        /// whether it is a random string (<see cref="SecretShape.LooksRandom(char[])"/>, or the
        /// user's own call). Random strings go to UniformDte over the smallest alphabet that holds
        /// them; human-chosen ones to PasswordDte, unless they are too long for it — then
        /// UniformDte is the best that is left, and the caller should warn. Generated passwords
        /// do not come here: they are <see cref="SecretEncoding.Plain"/>.
        /// </summary>
        public static SecretEncoding EncodingFor(char[] value, bool random, out string alphabet)
        {
            alphabet = "";
            if (!random && PasswordDte.CanEncode(value)) return SecretEncoding.Dte;
            alphabet = UniformDte.Smallest(value) ?? UniformDte.Printable;
            return SecretEncoding.Uniform;
        }

        /// <summary>
        /// Generates a password drawn uniformly from the full 95 printable ASCII characters — the
        /// very alphabet the cipher works over — into a pinned buffer the caller frees.
        ///
        /// That match is the point, not a detail. Decrypting a record under a wrong master
        /// password yields a uniform string over those 95 characters, so a password from the same
        /// distribution is indistinguishable from a wrong guess. Restrict the generator to, say,
        /// letters and digits and real entries would never contain '#' or '%' while wrong guesses
        /// would — which hands an attacker a free filter worth roughly 900:1 on a 16-character
        /// password. It is also why a generated password is stored without the DTE; see
        /// <see cref="Store"/>.
        /// </summary>
        public static char[] GeneratePassword(int length)
        {
            if (length <= 0) throw new ArgumentOutOfRangeException("length");

            // The configured entropy source generates, not just the one that encrypts.
            WarmUp();

            char[] chars = SecretMemory.Chars(length);
            try
            {
                if (CRincewind.Rng == null) FillFromOs(chars);
                else FillFromPlugin(chars);
                return chars;
            }
            catch
            {
                SecretMemory.Free(chars);
                throw;
            }
        }

        /// <summary>OS CSPRNG straight into pinned buffers; rejection keeps all 95 equally likely.</summary>
        private static void FillFromOs(char[] chars)
        {
            const int Range = CRincewind.AlphabetSize;
            const int Bound = (256 / Range) * Range;   // 190
            byte[] buffer = SecretMemory.Bytes(Math.Max(64, chars.Length * 2));
            try
            {
                using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
                {
                    int filled = 0, pos = buffer.Length;
                    while (filled < chars.Length)
                    {
                        if (pos == buffer.Length) { rng.GetBytes(buffer); pos = 0; }
                        int b = buffer[pos++];
                        if (b < Bound) chars[filled++] = (char)(CRincewind.AlphabetMin + b % Range);
                    }
                }
            }
            finally { SecretMemory.Free(buffer); }
        }

        /// <summary>
        /// Through the configured RNG plugin, which rejection-samples down to [32,126] itself.
        /// The plugin hands back its own byte array; it is zeroed at once, but it was allocated
        /// unpinned inside the plugin, which is out of this class's reach.
        /// </summary>
        private static void FillFromPlugin(char[] chars)
        {
            byte[] raw = CRincewind.QRNG(chars.Length, CRincewind.AlphabetMin, CRincewind.AlphabetMax);
            try
            {
                for (int i = 0; i < chars.Length; i++) chars[i] = (char)raw[i];
            }
            finally
            {
                Array.Clear(raw, 0, raw.Length);
            }
        }
    }
}
