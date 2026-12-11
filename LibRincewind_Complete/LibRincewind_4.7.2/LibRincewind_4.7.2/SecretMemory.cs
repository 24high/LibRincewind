/*
Copyright 2023 Dennis Michael Heine

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace LibRincewind_4._7._2
{
    /// <summary>
    /// Buffers for secret material that the garbage collector never copies and that are
    /// zeroed when released.
    ///
    /// WHY NOT JUST char[] AND Array.Clear
    /// -----------------------------------
    /// A managed array can be moved by a compacting GC at any allocation. The old location is
    /// not cleared, so wiping the array afterwards wipes only the newest copy. These buffers
    /// are pinned the moment they are allocated — before anything secret is written into
    /// them — so there is never an older copy to leave behind. String is never used for
    /// secrets at all: it is immutable and cannot be wiped.
    ///
    /// Every buffer handed out here must go back through <see cref="Free"/> (or a
    /// try/finally that calls it). Free zeroes the contents and releases the pin.
    /// </summary>
    public static class SecretMemory
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<object, GCHandle> Pins =
            new Dictionary<object, GCHandle>(new ReferenceComparer());

        /// <summary>A pinned, zero-filled character buffer.</summary>
        public static char[] Chars(int length)
        {
            char[] a = new char[Math.Max(0, length)];
            Pin(a);
            return a;
        }

        /// <summary>A pinned, zero-filled byte buffer.</summary>
        public static byte[] Bytes(int length)
        {
            byte[] a = new byte[Math.Max(0, length)];
            Pin(a);
            return a;
        }

        /// <summary>A pinned, zero-filled int buffer.</summary>
        public static int[] Ints(int length)
        {
            int[] a = new int[Math.Max(0, length)];
            Pin(a);
            return a;
        }

        /// <summary>A pinned, zero-filled uint buffer.</summary>
        public static uint[] UInts(int length)
        {
            uint[] a = new uint[Math.Max(0, length)];
            Pin(a);
            return a;
        }

        /// <summary>A pinned copy of <paramref name="count"/> characters of <paramref name="source"/>.</summary>
        public static char[] Copy(char[] source, int start, int count)
        {
            char[] a = Chars(count);
            if (count > 0) Array.Copy(source, start, a, 0, count);
            return a;
        }

        /// <summary>A pinned copy of <paramref name="source"/>.</summary>
        public static char[] Copy(char[] source)
        {
            return source == null ? Chars(0) : Copy(source, 0, source.Length);
        }

        /// <summary>Zeroes <paramref name="buffer"/> and releases its pin. Null is ignored.</summary>
        public static void Free(Array buffer)
        {
            if (buffer == null) return;
            Array.Clear(buffer, 0, buffer.Length);
            lock (Gate)
            {
                GCHandle h;
                if (Pins.TryGetValue(buffer, out h))
                {
                    h.Free();
                    Pins.Remove(buffer);
                }
            }
        }

        /// <summary>Ordinal equality of two character buffers, in time independent of where they differ.</summary>
        public static bool Equal(char[] a, char[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private static void Pin(Array a)
        {
            // Zero-length arrays hold nothing and are often shared; no point pinning them.
            if (a.Length == 0) return;
            lock (Gate) Pins[a] = GCHandle.Alloc(a, GCHandleType.Pinned);
        }

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public new bool Equals(object x, object y) { return ReferenceEquals(x, y); }
            public int GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
        }
    }
}
