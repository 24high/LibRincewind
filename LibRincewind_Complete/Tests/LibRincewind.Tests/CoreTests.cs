using LibRincewind_4._7._2;
using System;
using System.IO;

namespace LibRincewind.Tests
{
    // Nested in Harness so the checks can call Check, C and S unqualified without
    // "using static", which the C# 5 compiler of the in-memory test run does not know.
    internal static partial class Harness
    {
        /// <summary>Argon2id, the RW7/RW6 envelopes and the cipher core.</summary>
        internal static class CoreTests
        {
            private static string ChaCha20Path
            {
                get { return Path.Combine(PluginDir, "LibRincewindPlugin_ChaCha20_4.7.2.dll"); }
            }

            // ------------------------------------------------------------------ Argon2id --

            /// <summary>RFC 9106 section 5.3, the Argon2id test vector, through the library the cipher uses.</summary>
            public static void Argon2Rfc9106()
            {
                byte[] tag;
                using (var a = new Konscious.Security.Cryptography.Argon2id(Fill(32, 0x01)))
                {
                    a.Salt = Fill(16, 0x02);
                    a.KnownSecret = Fill(8, 0x03);
                    a.AssociatedData = Fill(12, 0x04);
                    a.MemorySize = 32;
                    a.Iterations = 3;
                    a.DegreeOfParallelism = 4;
                    tag = a.GetBytes(32);
                }
                Check(Hex(tag) == "0d640df58d78766c08c037a34a8b53c9d01ef0452d75b65eb52520e96b01e659",
                      "Konscious Argon2id matches the RFC 9106 test vector (" + Hex(tag) + ")");
            }

            private static byte[] Fill(int n, byte v)
            {
                byte[] b = new byte[n];
                for (int i = 0; i < n; i++) b[i] = v;
                return b;
            }

            // -------------------------------------------------------------- SecretMemory --

            public static void SecretMemoryBuffers()
            {
                char[] c = SecretMemory.Chars(8);
                for (int i = 0; i < c.Length; i++) c[i] = 'x';
                SecretMemory.Free(c);
                Check(Array.TrueForAll(c, ch => ch == '\0'), "Free zeroes a char buffer");

                byte[] b = SecretMemory.Bytes(16);
                for (int i = 0; i < b.Length; i++) b[i] = 0xAA;
                SecretMemory.Free(b);
                Check(Array.TrueForAll(b, x => x == 0), "Free zeroes a byte buffer");

                SecretMemory.Free(null);
                SecretMemory.Free(SecretMemory.Chars(0));
                Check(true, "Free accepts null and empty buffers");

                char[] src = C("abcdef");
                char[] part = SecretMemory.Copy(src, 2, 3);
                Check(new string(part) == "cde", "Copy(start, count)");
                SecretMemory.Free(part);

                char[] x1 = C("same"), x2 = C("same"), x3 = C("sane"), x4 = C("samee");
                Check(SecretMemory.Equal(x1, x2) && !SecretMemory.Equal(x1, x3) && !SecretMemory.Equal(x1, x4),
                      "Equal compares content and length");
                foreach (char[] f in new[] { src, x1, x2, x3, x4 }) SecretMemory.Free(f);
            }

            // ---------------------------------------------------------------------- RW7 --

            public static void Rw7()
            {
                CRincewind core = new CRincewind("", "", 16);
                const string Message = "The quick brown fox: 0123456789 !\"#$%&'()*+,-./ ~";

                string env = core.encryptString(C(Message), C("first half"), C("second half"));
                string[] parts = env.Split('.');
                Check(parts.Length == 6 && parts[0] == "RW7" && parts[4].EndsWith(";pw=len"),
                      "envelope is RW7 with length-prefixed passwords (" + parts[4] + ")");
                Check(S(core.decryptChars(env, C("first half"), C("second half"))) == Message, "round trip, built-in AES-CTR core");

                string wrong = S(core.decryptChars(env, C("first half"), C("second halF")));
                bool printable = true;
                foreach (char ch in wrong) if (ch < 32 || ch > 126) printable = false;
                Check(wrong != Message && wrong.Length == Message.Length && printable,
                      "wrong password: no error, a printable string of the same length");

                string again = core.encryptString(C(Message), C("first half"), C("second half"));
                Check(again != env, "every encryption draws fresh salts and IV");

                // The RW6 separator collided: ("a\x1Fb", "c") and ("a", "b\x1Fc") gave the same key.
                string split = core.encryptString(C(Message), C("a\u001Fb"), C("c"));
                Check(S(core.decryptChars(split, C("a"), C("b\u001Fc"))) != Message,
                      "0x1F collision fixed: (a\\x1Fb, c) and (a, b\\x1Fc) are different keys");
                Check(S(core.decryptChars(split, C("a\u001Fb"), C("c"))) == Message, "... and the right pair still decrypts");

                if (ChaCha20Available)
                {
                    CRincewind chacha = new CRincewind(ChaCha20Path, "", 12);
                    string e2 = chacha.encryptString(C(Message), C("first half"), C("second half"));
                    Check(S(chacha.decryptChars(e2, C("first half"), C("second half"))) == Message, "round trip, ChaCha20 plugin");
                    Check(S(core.decryptChars(e2, C("first half"), C("second half"))) != Message,
                          "the plugin really changes the keystream");
                }
                else Skip("ChaCha20 round trip (plugin not loadable here)");

                CCryptData d = core.encryptCCD(C("abc"), C("p"), C("q"), null, null);
                Check(d.CryptedData.Length == 3 && d.Key == "", "ciphertext as long as the plaintext, no key material in the record");
            }

            // ---------------------------------------------------------------------- RW6 --

            /// <summary>
            /// RW6 is no longer written, so a legacy envelope is built from an RW7 one with the same
            /// Argon2id input: RW7 joins ("hello", p2) as 00000005|hello|0000001F|p2 for a 31-char
            /// p2, which is exactly how RW6 joins ("\0\0\0\x05hello\0\0\0", p2) — p1 | 0x1F | p2.
            /// Reading it back with those passwords proves the legacy path joins with 0x1F.
            /// </summary>
            public static void Rw6()
            {
                CRincewind core = new CRincewind("", "", 16);
                const string Message = "legacy record";
                string p2 = new string('k', 31);

                string rw7 = core.encryptString(C(Message), C("hello"), C(p2));
                string[] parts = rw7.Split('.');
                parts[0] = "RW6";
                parts[4] = parts[4].Replace(";pw=len", "");
                string rw6 = string.Join(".", parts);

                Check(S(core.decryptChars(rw6, C("\0\0\0\u0005hello\0\0\0"), C(p2))) == Message,
                      "RW6 envelope decrypts with the 0x1F-joined passwords");
                Check(S(core.decryptChars(rw6, C("hello"), C(p2))) != Message,
                      "RW6 envelope is not read with the RW7 join");

                string[] bad = rw7.Split('.');
                bad[0] = "RW6";
                Throws<FormatException>(() => core.decryptChars(string.Join(".", bad), C("hello"), C(p2)),
                      "RW6 tag with ;pw=len is rejected as malformed");
                bad = rw6.Split('.');
                bad[0] = "RW7";
                Throws<FormatException>(() => core.decryptChars(string.Join(".", bad), C("hello"), C(p2)),
                      "RW7 tag without ;pw=len is rejected as malformed");
            }

            // ------------------------------------------------------------------ parsing --

            public static void Parsing()
            {
                CRincewind core = new CRincewind("", "", 16);
                string env = core.encryptString(C("abc"), C("p"), C("q"));
                string[] parts = env.Split('.');

                parts[0] = "RW5";
                Throws<FormatException>(() => core.decryptChars(string.Join(".", parts), C("p"), C("q")), "RW5 (PBKDF2) envelope is refused");
                Throws<FormatException>(() => core.decryptChars("not an envelope", C("p"), C("q")), "garbage is refused");

                parts = env.Split('.');
                parts[4] = "argon2id;m=99999999;t=1;p=1;pw=len";
                Throws<FormatException>(() => core.decryptChars(string.Join(".", parts), C("p"), C("q")),
                      "a hostile memory cost is refused instead of allocated");

                Throws<ArgumentOutOfRangeException>(() => core.encryptString(C("café"), C("p"), C("q")),
                      "non-ASCII plaintext is refused");
                Check(CRincewind.IsSupported(C(" ~abc")) && !CRincewind.IsSupported(C("é")) && !CRincewind.IsSupported(C("\t")),
                      "IsSupported(char[]) is exactly U+0020..U+007E");
            }

            // ------------------------------------------------------------------ vectors --

            // Written once by this build (--golden) with m=64, t=1, p=1 and pinned here: a change to
            // the key schedule, the keystream or the envelope makes these fail, and every existing
            // vault would become unreadable with it.
            private const string GoldenCore =
                "RW7.I4rwIx9n8VDUdxZ/l1pxnB5Fgi6/KITDTJcBQx5Fklg=.CVKneKUGIi4zKzGvMRWvC7LOGST4le/W5GjlMlhDoEk=.4XuX09smPiM9nxwPw/Lyrg==.argon2id;m=64;t=1;p=1;pw=len.Y0ZQWEheME4pJDVbJDp8cyN1Ol1QP29BMm5qRU9fQ0lGYiFiKmhvZF5kWDJZ";
            // Not yet pinned: the build machine's application control policy blocks loading the
            // plugin from disk. Generate it with run-tests.ps1 -Golden where the plugin loads,
            // and paste it here.
            private const string GoldenChaCha20 = "";
            private const string GoldenPlain = "Golden vector: \"Hello, Rincewind!\" 0123456789";

            public static void Vectors()
            {
                CRincewind core = new CRincewind("", "", 16);
                Check(S(core.decryptChars(GoldenCore, C("golden one"), C("golden two"))) == GoldenPlain,
                      "pinned RW7 envelope (AES-CTR core) still decrypts");

                if (GoldenChaCha20.Length == 0) { Skip("pinned RW7 envelope (ChaCha20): none pinned yet, see GoldenChaCha20"); return; }
                if (!ChaCha20Available) { Skip("pinned RW7 envelope (ChaCha20): plugin not loadable here"); return; }
                CRincewind chacha = new CRincewind(ChaCha20Path, "", 12);
                Check(S(chacha.decryptChars(GoldenChaCha20, C("golden one"), C("golden two"))) == GoldenPlain,
                      "pinned RW7 envelope (ChaCha20) still decrypts");
            }

            public static void PrintGolden()
            {
                CRincewind core = new CRincewind("", "", 16);
                Console.WriteLine("GoldenCore     = " + Literal(core.encryptString(C(GoldenPlain), C("golden one"), C("golden two"))));
                if (!ChaCha20Available) return;
                CRincewind chacha = new CRincewind(ChaCha20Path, "", 12);
                Console.WriteLine("GoldenChaCha20 = " + Literal(chacha.encryptString(C(GoldenPlain), C("golden one"), C("golden two"))));
            }
        }
    }
}
