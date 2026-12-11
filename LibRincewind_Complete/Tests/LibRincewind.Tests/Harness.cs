using LibRincewind_4._7._2;
using System;
using System.Text;

namespace LibRincewind.Tests
{
    /// <summary>
    /// Minimal test harness: every check prints PASS or FAIL, the exit code is the number of
    /// failures. No test framework, so nothing beyond the solution's own packages is needed.
    ///
    ///   LibRincewind.Tests.exe            run everything
    ///   LibRincewind.Tests.exe --golden   print the values the regression vectors pin
    /// </summary>
    internal static partial class Harness
    {
        private static int failures, passes, skips;
        private static string section = "";

        /// <summary>
        /// Where the run-time plugins (ChaCha20) are. Next to the test program normally; the
        /// in-memory run (run-tests.ps1 -InMemory) sets LIBRINCEWIND_TEST_PLUGINS.
        /// </summary>
        public static string PluginDir
        {
            get
            {
                string d = Environment.GetEnvironmentVariable("LIBRINCEWIND_TEST_PLUGINS");
                return string.IsNullOrEmpty(d) ? AppDomain.CurrentDomain.BaseDirectory : d;
            }
        }

        private static bool? chacha;

        /// <summary>
        /// True if the ChaCha20 plugin can be loaded. Where an application control policy blocks
        /// unsigned DLLs from disk it cannot; the plugin checks are then reported as SKIP.
        /// </summary>
        public static bool ChaCha20Available
        {
            get
            {
                if (!chacha.HasValue)
                {
                    try { new CRincewind(System.IO.Path.Combine(PluginDir, "LibRincewindPlugin_ChaCha20_4.7.2.dll"), "", 12); chacha = true; }
                    catch (Exception ex)
                    {
                        chacha = false;
                        Console.WriteLine("NOTE  ChaCha20 plugin not loadable here: " + ex.GetBaseException().Message);
                    }
                }
                return chacha.Value;
            }
        }

        public static void Skip(string what)
        {
            skips++;
            Console.WriteLine("SKIP  " + what);
        }

        /// <summary>Entry point for the in-memory run, which cannot start an .exe.</summary>
        public static int RunAll(string[] args) { return Main(args); }

        [STAThread]
        private static int Main(string[] args)
        {
            failures = passes = skips = 0;
            try { Console.OutputEncoding = Encoding.UTF8; } catch (System.IO.IOException) { }
            bool golden = args.Length > 0 && args[0] == "--golden";

            // Small Argon2id costs: the tests check the construction, not the work factor.
            CRincewind.Argon2MemoryKiB = 64;
            CRincewind.Argon2Iterations = 1;
            CRincewind.Argon2Parallelism = 1;

            if (golden)
            {
                HoneyTests.PrintGolden();
                CoreTests.PrintGolden();
                return 0;
            }

            Run("Argon2id (RFC 9106)", CoreTests.Argon2Rfc9106);
            Run("SecretMemory", CoreTests.SecretMemoryBuffers);
            Run("RW7 envelopes", CoreTests.Rw7);
            Run("RW6 envelopes (legacy)", CoreTests.Rw6);
            Run("Envelope parsing", CoreTests.Parsing);
            Run("Regression vectors (cipher)", CoreTests.Vectors);
            Run("UniformDte", HoneyTests.Uniform);
            Run("PasswordDte", HoneyTests.Password);
            Run("SecretShape", HoneyTests.Shape);
            Run("ConditionedDte", HoneyTests.Conditioned);
            Run("Regression vectors (DTEs)", HoneyTests.Vectors);
            Run("Vault file format", VaultTests.FileFormat);
            Run("VaultCrypto", VaultTests.Crypto);
            Run("Settings", VaultTests.Settings);

            Console.WriteLine();
            Console.WriteLine(failures == 0
                ? "ALL " + passes + " CHECKS PASSED" + (skips > 0 ? ", " + skips + " SKIPPED" : "")
                : failures + " OF " + (passes + failures) + " CHECKS FAILED" + (skips > 0 ? ", " + skips + " SKIPPED" : ""));
            return failures;
        }

        private static void Run(string name, Action test)
        {
            section = name;
            Console.WriteLine();
            Console.WriteLine("== " + name);
            try { test(); }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("FAIL  unexpected exception: " + ex);
            }
        }

        public static void Check(bool ok, string what)
        {
            if (ok) passes++; else failures++;
            Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what);
        }

        public static void Throws<T>(Action a, string what) where T : Exception
        {
            try { a(); Check(false, what + " (no exception)"); }
            catch (T) { Check(true, what); }
            catch (Exception ex) { Check(false, what + " (threw " + ex.GetType().Name + ")"); }
        }

        // Test values only. These turn plain test strings into the pinned buffers the APIs
        // take, and back; real code never puts a password into a String.
        public static char[] C(string s)
        {
            char[] c = SecretMemory.Chars(s.Length);
            s.CopyTo(0, c, 0, s.Length);
            return c;
        }

        public static string S(char[] c)
        {
            try { return new string(c); }
            finally { SecretMemory.Free(c); }
        }

        /// <summary>A fixed, reproducible seed string over the 95 printable characters.</summary>
        public static char[] FixedSeed(int length, int salt)
        {
            char[] c = SecretMemory.Chars(length);
            uint x = (uint)(2463534242 + salt * 7919);
            for (int i = 0; i < length; i++)
            {
                x ^= x << 13; x ^= x >> 17; x ^= x << 5;   // xorshift32
                c[i] = (char)(32 + x % 95);
            }
            return c;
        }

        public static string Hex(byte[] b)
        {
            StringBuilder sb = new StringBuilder(b.Length * 2);
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        /// <summary>C# literal for a string, for --golden output.</summary>
        public static string Literal(string s)
        {
            StringBuilder sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }
}
