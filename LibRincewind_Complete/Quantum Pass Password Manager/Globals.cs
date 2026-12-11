using LibRincewind_4._7._2;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using System.Diagnostics;
using System.Security;
using System.Drawing;
using System.Windows.Forms;

namespace Quantum_Pass_Password_Manager
{
    public static class Globals
    {

        // Private: nothing outside this class has any business reading the raw store, and it
        // used to be public static, reachable from every line of code in the process.
        private static readonly SecureString _MasterPass = new SecureString();

        /// <summary>Zeroes the stored master password. Called when the vault closes.</summary>
        public static void ClearMasterPass()
        {
            _MasterPass.Clear();
        }

        /// <summary>
        /// Stores the master password. It comes from a <see cref="MetroSecureField"/> as a
        /// pinned buffer and is never a String anywhere on its way; the caller still owns and
        /// frees <paramref name="value"/>.
        /// </summary>
        public static void SetMasterPassword(char[] value)
        {
            Secrets.Load(_MasterPass, value);
        }

        /// <summary>True once a master password is set.</summary>
        public static bool HasMasterPassword { get { return _MasterPass.Length > 0; } }

        /// <summary>
        /// Hands the master password to <paramref name="use"/> as two wipeable character
        /// arrays — the two halves CRincewind expects — and zeroes them again afterwards.
        ///
        /// This replaces a String-returning property. .NET strings are immutable, the GC does
        /// not zero what it collects, and a compaction may move a string and leave the old
        /// copy behind, so a String password is unerasable by construction. On this path the
        /// password exists only as char[] and as the BSTR, both of which are zeroed in a
        /// finally block, so nothing survives the call.
        /// </summary>
        public static T UseMasterPassword<T>(Func<char[], char[], T> use)
        {
            if (use == null) throw new ArgumentNullException("use");

            // All three buffers are pinned from allocation on, so the GC never moves them and
            // leaves a copy behind; SecretMemory.Free zeroes and unpins them.
            char[] all = Secrets.ToChars(_MasterPass);
            char[] half1 = null, half2 = null;
            try
            {
                int split = all.Length / 2;
                half1 = SecretMemory.Copy(all, 0, split);
                half2 = SecretMemory.Copy(all, split, all.Length - split);

                return use(half1, half2);
            }
            finally
            {
                SecretMemory.Free(all);
                SecretMemory.Free(half1);
                SecretMemory.Free(half2);
            }
        }

        // The plain WinForms input boxes that used to live here were replaced by the Metro
        // dialogs in MetroDialogs.cs.
    }
}
