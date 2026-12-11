// UniformDte — distribution-transforming encoder for random strings over a known alphabet.
//
// WHY THIS EXISTS NEXT TO PasswordDte
// -----------------------------------
// Honey encryption hides the right key only when a wrong key decodes to something drawn from
// the same distribution as the real secret. PasswordDte models human-chosen passwords, so its
// decoys look like "monkey2004". A secret that is itself random — a 32-digit hex token, a
// 16-digit number, a pasted "x7#Kp!2qZw" — is not drawn from that distribution, and among
// human-looking decoys the real one would stand out and betray the key.
//
// This encoder is for those. The secret is treated as uniform over A^L, where A is one of a
// fixed set of public alphabets and L its length. Encode maps it to a seed over the 95
// printable ASCII characters (what the RW cipher works over); Decode maps ANY seed of the
// right length back to a string in A^L. A wrong key decrypts to a uniform seed, and a uniform
// seed decodes to a (statistically) uniform member of A^L: a decoy shaped exactly like the
// real secret — same alphabet, same length.
//
// CONSTRUCTION
// ------------
//  M = |A|^L, N = rank of the secret in A^L (0 <= N < M).
//  n = smallest n with 95^n >= M, plus Slack symbols. B = floor(95^n / M).
//  Encode: k uniform in [0, B), S = k*M + N, written as n base-95 digits.
//  Decode: S = the n base-95 digits (anything that is not printable ASCII, and anything
//          missing, counts as 0), N = S mod M, written as L digits over A. Total: never throws.
//
// UNIFORMITY. For a uniform secret the encoded seed is uniform over [0, B*M), which differs
// from uniform over [0, 95^n) by less than M / 95^n <= 95^-Slack. A uniform seed (wrong key)
// gives S mod M within the same distance of uniform over A^L. With Slack = 8 both distances are
// below 1.5e-16: no test can tell the right key's output from a wrong key's.
//
// MEMORY. S and N are the secret in another base, so they never live in a BigInteger (whose
// internal arrays cannot be wiped). They are computed in pinned uint[] buffers with schoolbook
// multiply-add and divide-by-small, and wiped. BigInteger is used only for M, n and B, which
// depend on nothing but the public alphabet and length.
//
// WHAT IS PUBLIC. The alphabet name and the length L are metadata the caller stores in clear.
// They are the same under every candidate key, so they are not a key check; they only say what
// kind of secret is stored, which the seed length would reveal anyway.

using System;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace LibRincewind_4._7._2
{
    public static class UniformDte
    {
        public const string Digits = "digits";
        public const string HexLower = "hex";
        public const string HexUpper = "HEX";
        public const string Lower = "lower";
        public const string Upper = "upper";
        public const string LowerDigits = "lower-digits";
        public const string UpperDigits = "upper-digits";
        public const string Letters = "letters";
        public const string Alnum = "alnum";
        public const string Base64Url = "base64url";
        public const string Printable = "printable";

        /// <summary>Extra seed symbols beyond what the secret needs; sets the statistical distance (95^-Slack).</summary>
        public const int Slack = 8;

        private const int SeedBase = 95;
        private const int SeedMin = 32;

        private const string D = "0123456789";
        private const string LC = "abcdefghijklmnopqrstuvwxyz";
        private const string UC = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

        // Smallest first: Smallest() returns the first one that holds every character.
        private static readonly string[] Names =
        {
            Digits, HexLower, HexUpper, Lower, Upper, LowerDigits, UpperDigits,
            Letters, Alnum, Base64Url, Printable
        };

        private static readonly string[] Sets =
        {
            D, D + "abcdef", D + "ABCDEF", LC, UC, D + LC, D + UC,
            UC + LC, D + UC + LC, UC + LC + D + "-_", PrintableChars()
        };

        /// <summary>Rank[a][c] = position of character c in alphabet a, or -1.</summary>
        private static readonly int[][] Rank = BuildRanks();

        private static string PrintableChars()
        {
            StringBuilder sb = new StringBuilder(SeedBase);
            for (int c = SeedMin; c < SeedMin + SeedBase; c++) sb.Append((char)c);
            return sb.ToString();
        }

        private static int[][] BuildRanks()
        {
            int[][] r = new int[Sets.Length][];
            for (int a = 0; a < Sets.Length; a++)
            {
                r[a] = new int[128];
                for (int c = 0; c < 128; c++) r[a][c] = -1;
                for (int i = 0; i < Sets[a].Length; i++) r[a][Sets[a][i]] = i;
            }
            return r;
        }

        /// <summary>The names of all alphabets, smallest first.</summary>
        public static string[] AlphabetNames { get { return (string[])Names.Clone(); } }

        public static bool IsKnown(string alphabet)
        {
            return Array.IndexOf(Names, alphabet) >= 0;
        }

        private static int IndexOf(string alphabet)
        {
            int i = Array.IndexOf(Names, alphabet);
            if (i < 0) throw new ArgumentException("Unknown alphabet '" + alphabet + "'.", "alphabet");
            return i;
        }

        /// <summary>The characters of <paramref name="alphabet"/>, in rank order.</summary>
        public static string Characters(string alphabet)
        {
            return Sets[IndexOf(alphabet)];
        }

        /// <summary>
        /// The smallest alphabet that holds every character of <paramref name="s"/>, or null
        /// if <paramref name="s"/> is empty or has characters outside printable ASCII.
        /// </summary>
        public static string Smallest(char[] s)
        {
            if (s == null || s.Length == 0) return null;
            for (int a = 0; a < Sets.Length; a++)
            {
                bool all = true;
                for (int i = 0; i < s.Length && all; i++)
                    if (s[i] >= 128 || Rank[a][s[i]] < 0) all = false;
                if (all) return Names[a];
            }
            return null;
        }

        /// <summary>Seed length for a secret of <paramref name="length"/> characters over <paramref name="alphabet"/>.</summary>
        public static int SeedLength(string alphabet, int length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            BigInteger m = BigInteger.Pow(Characters(alphabet).Length, length);
            int n = 0;
            BigInteger p = BigInteger.One;
            while (p < m) { p *= SeedBase; n++; }
            return n + Slack;
        }

        /// <summary>
        /// Encodes <paramref name="secret"/> into a seed over printable ASCII, returned in a
        /// pinned buffer the caller releases with <see cref="SecretMemory.Free"/>. Encrypt the
        /// seed, and store <paramref name="alphabet"/> and the secret's length alongside it.
        /// </summary>
        public static char[] Encode(char[] secret, string alphabet)
        {
            if (secret == null) throw new ArgumentNullException("secret");
            int ai = IndexOf(alphabet);
            int a = Sets[ai].Length;
            int length = secret.Length;
            for (int i = 0; i < length; i++)
                if (secret[i] >= 128 || Rank[ai][secret[i]] < 0)
                    throw new ArgumentOutOfRangeException("secret",
                        "Character at index " + i + " is not in the alphabet '" + alphabet + "'.");

            int n = SeedLength(alphabet, length);

            // B = floor(95^n / a^L) depends only on public values. B < 95^(Slack+1) < 2^63.
            ulong blocks = (ulong)(BigInteger.Pow(SeedBase, n) / BigInteger.Pow(a, length));

            uint[] s = SecretMemory.UInts(WordsFor(n));
            char[] seed = SecretMemory.Chars(n);
            try
            {
                // S = k * a^L + N, built as ((k * a + d1) * a + d2) ...
                ulong k = RandomBelow(blocks);
                s[0] = (uint)k;
                s[1] = (uint)(k >> 32);
                k = 0;
                for (int i = 0; i < length; i++)
                    MulAdd(s, (uint)a, (uint)Rank[ai][secret[i]]);

                for (int i = n - 1; i >= 0; i--)
                    seed[i] = (char)(SeedMin + DivSmall(s, SeedBase));
                return seed;
            }
            catch
            {
                SecretMemory.Free(seed);
                throw;
            }
            finally
            {
                SecretMemory.Free(s);
            }
        }

        /// <summary>
        /// Turns any seed into a string of <paramref name="length"/> characters over
        /// <paramref name="alphabet"/>, in a pinned buffer the caller releases. Total: a wrong
        /// key's garbage decodes to a decoy of the same shape as the real secret, and this method
        /// never throws for a known alphabet.
        /// </summary>
        public static char[] Decode(char[] seed, string alphabet, int length)
        {
            string chars = Sets[IndexOf(alphabet)];
            if (length <= 0) return SecretMemory.Chars(0);

            int n = SeedLength(alphabet, length);
            uint[] s = SecretMemory.UInts(WordsFor(n));
            char[] result = SecretMemory.Chars(length);
            try
            {
                for (int i = 0; i < n; i++)
                {
                    uint d = 0;
                    if (seed != null && i < seed.Length)
                    {
                        int v = seed[i] - SeedMin;
                        if (v >= 0 && v < SeedBase) d = (uint)v;
                    }
                    MulAdd(s, SeedBase, d);
                }

                // The lowest L base-a digits of S are S mod a^L, i.e. the rank N.
                for (int i = length - 1; i >= 0; i--)
                    result[i] = chars[(int)DivSmall(s, (uint)chars.Length)];
                return result;
            }
            finally
            {
                SecretMemory.Free(s);
            }
        }

        // ------------------------------------------------- wipeable big arithmetic --

        /// <summary>Words to hold any value below 95^n with room for the multiply-add steps.</summary>
        private static int WordsFor(int n)
        {
            // log2(95) < 6.58 bits per symbol, plus one spare word.
            return (int)Math.Ceiling(n * 6.58 / 32.0) + 2;
        }

        /// <summary>s = s * m + add (little-endian 32-bit words).</summary>
        private static void MulAdd(uint[] s, uint m, uint add)
        {
            ulong carry = add;
            for (int i = 0; i < s.Length; i++)
            {
                ulong t = (ulong)s[i] * m + carry;
                s[i] = (uint)t;
                carry = t >> 32;
            }
        }

        /// <summary>s = s / d, returns s mod d.</summary>
        private static uint DivSmall(uint[] s, uint d)
        {
            ulong rem = 0;
            for (int i = s.Length - 1; i >= 0; i--)
            {
                ulong t = (rem << 32) | s[i];
                s[i] = (uint)(t / d);
                rem = t % d;
            }
            return (uint)rem;
        }

        /// <summary>Uniform in [0, bound) by rejection sampling (acceptance at least 1/2).</summary>
        private static ulong RandomBelow(ulong bound)
        {
            if (bound <= 1) return 0;
            ulong mask = bound - 1;
            mask |= mask >> 1; mask |= mask >> 2; mask |= mask >> 4;
            mask |= mask >> 8; mask |= mask >> 16; mask |= mask >> 32;

            byte[] buf = SecretMemory.Bytes(8);
            try
            {
                using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
                {
                    while (true)
                    {
                        rng.GetBytes(buf);
                        ulong v = BitConverter.ToUInt64(buf, 0) & mask;
                        if (v < bound) return v;
                    }
                }
            }
            finally { SecretMemory.Free(buf); }
        }

        // ------------------------------------------------- String compatibility ---
        // NOT FOR SECRETS: a String cannot be wiped. For tests and callers that already hold one.

        public static string Smallest(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            char[] c = Pinned(s);
            try { return Smallest(c); } finally { SecretMemory.Free(c); }
        }

        public static string Encode(string secret, string alphabet)
        {
            if (secret == null) throw new ArgumentNullException("secret");
            char[] c = Pinned(secret), seed = null;
            try { seed = Encode(c, alphabet); return new string(seed); }
            finally { SecretMemory.Free(c); SecretMemory.Free(seed); }
        }

        public static string Decode(string seed, string alphabet, int length)
        {
            char[] c = Pinned(seed ?? ""), p = null;
            try { p = Decode(c, alphabet, length); return new string(p); }
            finally { SecretMemory.Free(c); SecretMemory.Free(p); }
        }

        private static char[] Pinned(string s)
        {
            char[] c = SecretMemory.Chars(s.Length);
            s.CopyTo(0, c, 0, s.Length);
            return c;
        }
    }
}
