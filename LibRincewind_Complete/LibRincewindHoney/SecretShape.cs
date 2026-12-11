// SecretShape — decides whether a typed-in secret looks like a random string or like a
// human-chosen password.
//
// THIS IS PART OF THE STORAGE FORMAT. The verdict is stored with each entry, and decoding uses
// this very function to keep decoys consistent with that verdict (see ConditionedDte). Changing
// what it returns for any string changes how existing entries decode. Add LooksRandomV2 instead.
// The test project pins its behaviour with fixed examples.

using System;

namespace LibRincewind_4._7._2
{
    public static class SecretShape
    {
        /// <summary>
        /// Version 1 of the random-or-human guess. Only a default for the user, who can
        /// override the storage mode; the verdict itself is stored as public metadata.
        ///  * Fits PasswordDte's structured templates (words, years, common digit groups) → human.
        ///  * Shorter than 8 characters → human.
        ///  * Digits only → random (a long number nobody makes up).
        ///  * Letters of one case only: at least 12 of them with under 30 % vowels → random.
        ///  * Otherwise: class switches (lower / upper / digit / other) at least 60 % as frequent
        ///    as in a uniform string over the same alphabet → random. Switches humans make anyway
        ///    (a capital starting a word, leetspeak inside a word) do not count.
        /// Works on the buffer in place and makes no copy except a pinned, wiped one.
        /// </summary>
        public static bool LooksRandom(char[] value)
        {
            if (value == null || value.Length < 8) return false;
            if (PasswordDte.IsStructured(value)) return false;

            string alphabet = UniformDte.Smallest(value);
            if (alphabet == null) return false;
            if (alphabet == UniformDte.Digits) return true;

            string chars = UniformDte.Characters(alphabet);
            int[] size = new int[4];
            foreach (char c in chars) size[ClassOf(c)]++;
            int classes = 0;
            double same = 0;
            for (int k = 0; k < 4; k++)
            {
                if (size[k] == 0) continue;
                classes++;
                double p = (double)size[k] / chars.Length;
                same += p * p;
            }

            if (classes == 1)
            {
                // One case of letters only: English text has ~40 % vowels (y counted), a random
                // string ~23 %.
                if (value.Length < 12) return false;
                int vowels = 0;
                for (int i = 0; i < value.Length; i++)
                {
                    char c = value[i];
                    if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
                    if (c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u' || c == 'y') vowels++;
                }
                return vowels < 0.3 * value.Length;
            }

            // Leet is not undone for hex strings, where 0/1/3/7 between letters is just a digit.
            bool unleet = alphabet != UniformDte.HexLower && alphabet != UniformDte.HexUpper;
            char[] s = SecretMemory.Copy(value);
            try
            {
                if (unleet) UnleetInsideWords(value, s);

                int switches = 0;
                for (int i = 1; i < s.Length; i++)
                {
                    int prev = ClassOf(s[i - 1]), cur = ClassOf(s[i]);
                    if (prev != cur && !(prev == 1 && cur == 0)) switches++;
                }

                // What a uniform string over the same alphabet would show on average.
                double pLower = (double)size[0] / chars.Length, pUpper = (double)size[1] / chars.Length;
                double expected = (value.Length - 1) * (1 - same - pUpper * pLower);
                return switches >= 0.6 * expected;
            }
            finally { SecretMemory.Free(s); }
        }

        /// <summary>String form, for tests. Not for secrets: a String cannot be wiped.</summary>
        public static bool LooksRandom(string value)
        {
            if (value == null) return false;
            char[] c = SecretMemory.Chars(value.Length);
            value.CopyTo(0, c, 0, value.Length);
            try { return LooksRandom(c); }
            finally { SecretMemory.Free(c); }
        }

        /// <summary>Writes into <paramref name="target"/> the source with leet undone where both neighbours are letters.</summary>
        private static void UnleetInsideWords(char[] source, char[] target)
        {
            const string from = "@4$50137", to = "aassoiet";
            for (int i = 1; i + 1 < source.Length; i++)
            {
                if (ClassOf(source[i - 1]) > 1 || ClassOf(source[i + 1]) > 1) continue;   // both neighbours letters
                int k = from.IndexOf(source[i]);
                if (k >= 0) target[i] = to[k];
            }
        }

        private static int ClassOf(char c)
        {
            if (c >= 'a' && c <= 'z') return 0;
            if (c >= 'A' && c <= 'Z') return 1;
            if (c >= '0' && c <= '9') return 2;
            return 3;
        }
    }
}
