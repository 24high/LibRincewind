using LibRincewind_4._7._2;
using System;
using System.Collections.Generic;

namespace LibRincewind.Tests
{
    // Nested in Harness so the checks can call Check, C and S unqualified without
    // "using static", which the C# 5 compiler of the in-memory test run does not know.
    internal static partial class Harness
    {
        /// <summary>The honey-encryption encoders: UniformDte, PasswordDte, ConditionedDte, SecretShape.</summary>
        internal static class HoneyTests
        {
            private static readonly Random Rnd = new Random(20261204);

            private static char[] RandomSeed(int length)
            {
                char[] c = SecretMemory.Chars(length);
                for (int i = 0; i < length; i++) c[i] = (char)(32 + Rnd.Next(95));
                return c;
            }

            // ---------------------------------------------------------------- UniformDte --

            public static void Uniform()
            {
                bool roundTrip = true, shape = true;
                foreach (string a in UniformDte.AlphabetNames)
                {
                    string chars = UniformDte.Characters(a);
                    for (int len = 1; len <= 64; len += 7)
                    {
                        char[] secret = SecretMemory.Chars(len);
                        for (int i = 0; i < len; i++) secret[i] = chars[Rnd.Next(chars.Length)];
                        char[] seed = UniformDte.Encode(secret, a);
                        if (seed.Length != UniformDte.SeedLength(a, len)) roundTrip = false;
                        foreach (char c in seed) if (c < 32 || c > 126) roundTrip = false;
                        char[] back = UniformDte.Decode(seed, a, len);
                        if (!SecretMemory.Equal(back, secret)) roundTrip = false;

                        char[] fake = UniformDte.Decode(RandomSeed(seed.Length), a, len);
                        if (fake.Length != len) shape = false;
                        foreach (char c in fake) if (chars.IndexOf(c) < 0) shape = false;
                        foreach (char[] f in new[] { secret, seed, back, fake }) SecretMemory.Free(f);
                    }
                }
                Check(roundTrip, "round trip for all " + UniformDte.AlphabetNames.Length + " alphabets, lengths 1..64");
                Check(shape, "random seeds decode to strings of the same alphabet and length");
                Check(UniformDte.Decode(C("\u0001x"), UniformDte.Digits, 12).Length == 12 &&
                      UniformDte.Decode((char[])null, UniformDte.HexLower, 5).Length == 5, "Decode is total");

                // Decoys are uniform: every position of a 16-digit decoy, chi-square over 10 bins.
                int n = UniformDte.SeedLength(UniformDte.Digits, 16);
                int[] first = new int[10], last = new int[10];
                const int Trials = 20000;
                for (int t = 0; t < Trials; t++)
                {
                    char[] d = UniformDte.Decode(RandomSeed(n), UniformDte.Digits, 16);
                    first[d[0] - '0']++;
                    last[d[15] - '0']++;
                    SecretMemory.Free(d);
                }
                double chiFirst = Chi(first, Trials), chiLast = Chi(last, Trials);
                // 9 degrees of freedom: P(chi2 > 27.88) = 0.001.
                Check(chiFirst < 27.88 && chiLast < 27.88,
                      "decoy digits are flat (chi2 first " + chiFirst.ToString("F1") + ", last " + chiLast.ToString("F1") + ", limit 27.9)");

                Check(UniformDte.Smallest("3f2a9c") == UniformDte.HexLower && UniformDte.Smallest("12345") == UniformDte.Digits &&
                      UniformDte.Smallest("abc_-Z9") == UniformDte.Base64Url && UniformDte.Smallest("a b") == UniformDte.Printable,
                      "Smallest picks the smallest alphabet that holds the string");
            }

            private static double Chi(int[] counts, int total)
            {
                double expected = (double)total / counts.Length, chi = 0;
                foreach (int c in counts) chi += (c - expected) * (c - expected) / expected;
                return chi;
            }

            // --------------------------------------------------------------- PasswordDte --

            public static void Password()
            {
                string[] samples = { "dragon2011", "Sommer2024!", "correct horse battery staple", "P@ssw0rd",
                                     "iloveyou", "x7#Kp!2qZw", "123456", "a", "Tr0ub4dor&3" };
                foreach (string s in samples)
                {
                    char[] pw = C(s);
                    bool can = PasswordDte.CanEncode(pw);
                    bool ok = can;
                    if (can)
                    {
                        char[] seed = PasswordDte.Encode(pw);
                        ok = seed.Length == PasswordDte.SeedLength && S(PasswordDte.Decode(seed)) == s;
                    }
                    Check(ok, "round trip '" + s + "'");
                    SecretMemory.Free(pw);
                }

                char[] noise = SecretMemory.Chars(PasswordDte.MaxRawLength + 1);
                for (int i = 0; i < noise.Length; i++) noise[i] = "#%&*+=?^~"[i % 9];
                Check(!PasswordDte.CanEncode(noise), "unstructured input over MaxRawLength (" + PasswordDte.MaxRawLength + ") is not encodable");
                SecretMemory.Free(noise);

                bool total = true;
                for (int t = 0; t < 2000; t++)
                {
                    char[] d = PasswordDte.Decode(RandomSeed(PasswordDte.SeedLength));
                    if (d.Length == 0) total = false;
                    foreach (char c in d) if (c < 32 || c > 126) total = false;
                    SecretMemory.Free(d);
                }
                Check(total, "2000 random seeds decode to non-empty printable passwords, no exception");
            }

            // ---------------------------------------------------------------- SecretShape --

            public static readonly string[] Randoms =
                { "x7#Kp!2qZw", "3f2a9c0e7b1d4f6a8c2e0b9d7f5a3c1e", "4929123456781234", "kqzvjxmwpbtcrhfl", "Qm7xT2vR9pLk" };
            public static readonly string[] Humans =
                { "dragon2011", "Sommer2024!", "correct horse battery staple", "HelloWorld", "P@ssw0rd",
                  "iloveyoumorethananything", "deadbeef", "short1!" };

            /// <summary>SecretShape is part of the vault format: these verdicts must never change.</summary>
            public static void Shape()
            {
                foreach (string s in Randoms) Check(SecretShape.LooksRandom(C(s)), "random: " + s);
                foreach (string s in Humans) Check(!SecretShape.LooksRandom(C(s)), "human: " + s);
            }

            // ------------------------------------------------------------- ConditionedDte --

            public static void Conditioned()
            {
                string[][] cases =
                {
                    new[] { "dte", "dragon2011" }, new[] { "dte", "x7#Kp!2qZw" },
                    new[] { UniformDte.Base64Url, "aZ3-kq_9Lm2x" }, new[] { UniformDte.Alnum, "Qm7xT2vR9pLk" },
                    new[] { UniformDte.HexLower, "8c2e0b9d7f5a3c1e" }, new[] { UniformDte.Printable, "x7#Kp!2qZw" },
                    new[] { UniformDte.Lower, "kqzvjxmwpbtcrhfl" }
                };
                foreach (string[] cs in cases)
                {
                    string a = cs[0], secret = cs[1];
                    bool random = SecretShape.LooksRandom(secret);
                    ConditionedDte codec = Codec(a, secret.Length, random);

                    char[] seed = codec.Encode(C(secret));
                    bool ok = S(codec.Decode(seed)) == secret;
                    int seedLength = seed.Length;
                    SecretMemory.Free(seed);

                    int consistent = 0;
                    const int Trials = 200;
                    for (int t = 0; t < Trials; t++)
                    {
                        char[] d = codec.Decode(RandomSeed(seedLength));
                        bool fits = SecretShape.LooksRandom(d) == random &&
                                    (a == "dte" || (UniformDte.Smallest(d) == a && d.Length == secret.Length));
                        if (fits) consistent++;
                        SecretMemory.Free(d);
                    }
                    Check(ok && consistent == Trials, (a == "dte" ? "dte" : a.Length > 12 ? a.Substring(0, 12) + "…" : a) +
                          " '" + secret + "' (" + (random ? "random" : "human") + "): round trip, " +
                          consistent + "/" + Trials + " decoys match the public metadata");
                }

                Throws<ArgumentException>(() => Codec("dte", 0, true).Encode(C("dragon2011")),
                      "a secret that contradicts its own metadata is refused");
            }

            /// <summary>The same codec Quantum Pass builds for an entry with this metadata.</summary>
            private static ConditionedDte Codec(string alphabet, int length, bool random)
            {
                if (alphabet == "dte")
                    return new ConditionedDte(PasswordDte.SeedLength, s => PasswordDte.Decode(s), s => PasswordDte.Encode(s),
                                              s => SecretShape.LooksRandom(s) == random);
                return new ConditionedDte(UniformDte.SeedLength(alphabet, length),
                    s => UniformDte.Decode(s, alphabet, length), s => UniformDte.Encode(s, alphabet),
                    s => UniformDte.Smallest(s) == alphabet && SecretShape.LooksRandom(s) == random);
            }

            // -------------------------------------------------------------------- vectors --

            /// <summary>
            /// Fixed seeds and what they decode to. Decoding is the part of the format that must
            /// never change: a stored seed has to decode to the same password forever. Written once
            /// by this build (--golden) and pinned.
            /// </summary>
            private static IEnumerable<KeyValuePair<string, Func<string>>> Decodings()
            {
                yield return Pair("PasswordDte seed 1", () => S(PasswordDte.Decode(FixedSeed(PasswordDte.SeedLength, 1))));
                yield return Pair("PasswordDte seed 2", () => S(PasswordDte.Decode(FixedSeed(PasswordDte.SeedLength, 2))));
                yield return Pair("PasswordDte seed 3", () => S(PasswordDte.Decode(FixedSeed(PasswordDte.SeedLength, 3))));
                yield return Pair("UniformDte hex x16", () => S(UniformDte.Decode(FixedSeed(UniformDte.SeedLength(UniformDte.HexLower, 16), 4), UniformDte.HexLower, 16)));
                yield return Pair("UniformDte alnum x12", () => S(UniformDte.Decode(FixedSeed(UniformDte.SeedLength(UniformDte.Alnum, 12), 5), UniformDte.Alnum, 12)));
                yield return Pair("UniformDte digits x16", () => S(UniformDte.Decode(FixedSeed(UniformDte.SeedLength(UniformDte.Digits, 16), 6), UniformDte.Digits, 16)));
                yield return Pair("UniformDte printable x20", () => S(UniformDte.Decode(FixedSeed(UniformDte.SeedLength(UniformDte.Printable, 20), 7), UniformDte.Printable, 20)));
                yield return Pair("Conditioned dte human", () => S(Codec("dte", 0, false).Decode(FixedSeed(PasswordDte.SeedLength * 20, 8))));
                yield return Pair("Conditioned dte random", () => S(Codec("dte", 0, true).Decode(FixedSeed(PasswordDte.SeedLength * 40, 9))));
                yield return Pair("Conditioned alnum x12 random", () => S(Codec(UniformDte.Alnum, 12, true).Decode(FixedSeed(UniformDte.SeedLength(UniformDte.Alnum, 12) * 25, 10))));
            }

            private static KeyValuePair<string, Func<string>> Pair(string name, Func<string> f)
            {
                return new KeyValuePair<string, Func<string>>(name, f);
            }

            private static readonly string[] Golden =
            {
                "king9069",                    // PasswordDte seed 1
                "wheelsugar3!",                // PasswordDte seed 2
                "monkey9314",                  // PasswordDte seed 3
                "bc569bbf7f5cf9f5",        // UniformDte hex x16
                "TkLRH4TO5RME",                // UniformDte alnum x12
                "6108042507211228",        // UniformDte digits x16
                "c!p`md( J_4D!Z|`<Wqc",    // UniformDte printable x20
                "letmein1993",                 // Conditioned dte human
                "pT2beo0on27k44niw$Ltu",   // Conditioned dte random
                "Q4HgWyMeKToE"                 // Conditioned alnum x12 random
            };

            public static void Vectors()
            {
                int i = 0;
                foreach (var d in Decodings())
                {
                    string got = d.Value();
                    string want = i < Golden.Length ? Golden[i] : null;
                    Check(got == want, d.Key + " decodes to " + Literal(got));
                    i++;
                }
            }

            public static void PrintGolden()
            {
                foreach (var d in Decodings()) Console.WriteLine("            " + Literal(d.Value()) + ",   // " + d.Key);
            }
        }
    }
}
