// ConditionedDte — makes a DTE's decoys respect public metadata about the real secret.
//
// THE PROBLEM
// -----------
// A vault stores, in clear, facts about each secret: "random string over hex, 32 long",
// "human-chosen". Those facts are the same under every candidate key, so they are no key check
// by themselves. But an attacker can hold each candidate key's output against them. If a wrong
// key can decode to a hex string without a single letter while the real one, by construction,
// has one (else it would have been filed under "digits"), every such candidate is ruled out —
// a free filter. Decoys must be distributed like real secrets *given the metadata*.
//
// THE CONSTRUCTION
// ----------------
// Inner DTE with seed length n (UniformDte, PasswordDte), and a public predicate P that every
// real secret with this metadata satisfies. The seed is t inner seeds back to back.
//  Decode: decode the blocks in order and return the first result that satisfies P (the last
//          one if none does). Total, never throws.
//  Encode: simulate exactly that with fresh random blocks: draw random blocks until one decodes
//          to something satisfying P, put the real secret's inner encoding in that place
//          instead, and fill the rest with random blocks.
// For a uniform seed (a wrong key) Decode returns a sample of the inner DTE's distribution
// conditioned on P; for a secret drawn from that conditional distribution Encode produces the
// matching seed distribution. Both hold up to the chance that none of t blocks satisfies P,
// (1 - a)^t for acceptance rate a. t is chosen from a measured lower bound on a so that this is
// below 2^-SecurityBits, and is implied by the seed length (t = length / n), which therefore
// depends only on public metadata and sampling noise, never on the secret.

using System;
using System.Security.Cryptography;

namespace LibRincewind_4._7._2
{
    /// <summary>
    /// See the file header. All seeds, blocks and candidates are pinned character buffers that
    /// are wiped as soon as they are no longer needed (<see cref="SecretMemory"/>).
    /// </summary>
    public sealed class ConditionedDte
    {
        /// <summary>The chance that no block satisfies the predicate stays below 2^-SecurityBits.</summary>
        public const int SecurityBits = 40;

        private const int Samples = 1024;
        private const int MaxBlocks = 4096;
        private const int SeedBase = 95;
        private const int SeedMin = 32;

        private readonly int blockLength;
        private readonly Func<char[], char[]> innerDecode;
        private readonly Func<char[], char[]> innerEncode;
        private readonly Func<char[], bool> accept;

        /// <param name="blockLength">Seed length of the inner DTE.</param>
        /// <param name="decode">Inner Decode; must be total and return a buffer the caller frees.</param>
        /// <param name="encode">Inner Encode (secret to one inner seed, a buffer the caller frees).</param>
        /// <param name="accept">The public predicate every real secret with this metadata satisfies.</param>
        public ConditionedDte(int blockLength, Func<char[], char[]> decode, Func<char[], char[]> encode,
                              Func<char[], bool> accept)
        {
            if (blockLength <= 0) throw new ArgumentOutOfRangeException("blockLength");
            if (decode == null) throw new ArgumentNullException("decode");
            if (encode == null) throw new ArgumentNullException("encode");
            if (accept == null) throw new ArgumentNullException("accept");
            this.blockLength = blockLength;
            innerDecode = decode;
            innerEncode = encode;
            this.accept = accept;
        }

        /// <summary>Encodes into a pinned seed buffer the caller releases with <see cref="SecretMemory.Free"/>.</summary>
        public char[] Encode(char[] secret)
        {
            if (!accept(secret))
                throw new ArgumentException("The secret does not satisfy its own metadata.", "secret");

            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                int blocks = BlockCount(rng);
                char[] seed = SecretMemory.Chars(blocks * blockLength);
                try
                {
                    int place = blocks - 1;
                    for (int i = 0; i < blocks; i++)
                    {
                        char[] r = RandomBlock(rng);
                        try
                        {
                            if (Accepts(r)) { place = i; break; }
                            Array.Copy(r, 0, seed, i * blockLength, blockLength);   // rejected: stays
                        }
                        finally { SecretMemory.Free(r); }
                    }

                    char[] own = innerEncode(secret);
                    try
                    {
                        if (own.Length != blockLength)
                            throw new InvalidOperationException("Inner encoder returned a seed of the wrong length.");
                        Array.Copy(own, 0, seed, place * blockLength, blockLength);
                    }
                    finally { SecretMemory.Free(own); }

                    for (int i = place + 1; i < blocks; i++)
                    {
                        char[] r = RandomBlock(rng);
                        Array.Copy(r, 0, seed, i * blockLength, blockLength);
                        SecretMemory.Free(r);
                    }
                    return seed;
                }
                catch
                {
                    SecretMemory.Free(seed);
                    throw;
                }
            }
        }

        /// <summary>Decodes into a pinned buffer the caller releases. Total, never throws.</summary>
        public char[] Decode(char[] seed)
        {
            if (seed == null) seed = new char[0];
            int blocks = Math.Max(1, seed.Length / blockLength);
            char[] last = null;
            for (int i = 0; i < blocks; i++)
            {
                char[] block = SecretMemory.Chars(blockLength);
                int start = i * blockLength;
                int available = Math.Max(0, Math.Min(blockLength, seed.Length - start));
                if (available > 0) Array.Copy(seed, start, block, 0, available);

                SecretMemory.Free(last);
                try { last = innerDecode(block); }
                finally { SecretMemory.Free(block); }
                if (accept(last)) return last;
            }
            return last;
        }

        private bool Accepts(char[] block)
        {
            char[] d = innerDecode(block);
            try { return accept(d); }
            finally { SecretMemory.Free(d); }
        }

        /// <summary>
        /// Measures the acceptance rate on random blocks and picks the number of blocks from a
        /// conservative lower bound on it (three standard deviations).
        /// </summary>
        private int BlockCount(RandomNumberGenerator rng)
        {
            int hits = 0;
            for (int i = 0; i < Samples; i++)
            {
                char[] r = RandomBlock(rng);
                try { if (Accepts(r)) hits++; }
                finally { SecretMemory.Free(r); }
            }

            double low = Math.Max((hits - 3.0 * Math.Sqrt(hits + 1.0)) / Samples, hits / (4.0 * Samples));
            if (low <= 0) low = 1.0 / (4.0 * Samples);
            if (low >= 1) low = 1 - 1.0 / Samples;

            double t = Math.Ceiling(SecurityBits / -Math.Log(1 - low, 2));
            return (int)Math.Max(1, Math.Min(MaxBlocks, t));
        }

        private char[] RandomBlock(RandomNumberGenerator rng)
        {
            byte[] buf = SecretMemory.Bytes(blockLength);
            byte[] one = SecretMemory.Bytes(1);
            char[] c = SecretMemory.Chars(blockLength);
            try
            {
                rng.GetBytes(buf);
                for (int i = 0; i < blockLength; i++)
                {
                    int v = buf[i];
                    while (v >= 190)   // 190 = 2 * 95: rejection keeps the 95 symbols equally likely
                    {
                        rng.GetBytes(one);
                        v = one[0];
                    }
                    c[i] = (char)(SeedMin + v % SeedBase);
                }
                return c;
            }
            finally
            {
                SecretMemory.Free(buf);
                SecretMemory.Free(one);
            }
        }
    }
}