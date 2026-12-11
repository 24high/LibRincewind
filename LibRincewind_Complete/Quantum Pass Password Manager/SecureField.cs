using LibRincewind_4._7._2;
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Windows.Forms;

namespace Quantum_Pass_Password_Manager
{
    /// <summary>
    /// Helpers for secrets held in a <see cref="SecureString"/>.
    ///
    /// SecureString keeps its content encrypted in memory (DPAPI) and can be zeroed. The only
    /// ways out are <see cref="ToChars"/> (a pinned buffer the caller frees) and
    /// <see cref="Unprotect"/> (an unmanaged buffer that is zeroed when the callback returns).
    /// Neither ever creates a String.
    /// </summary>
    internal static class Secrets
    {
        /// <summary>The content as a pinned buffer; release it with <see cref="SecretMemory.Free"/>.</summary>
        public static char[] ToChars(SecureString s)
        {
            if (s == null || s.Length == 0) return SecretMemory.Chars(0);
            char[] chars = SecretMemory.Chars(s.Length);
            IntPtr p = Marshal.SecureStringToGlobalAllocUnicode(s);
            try { Marshal.Copy(p, chars, 0, chars.Length); }
            finally { Marshal.ZeroFreeGlobalAllocUnicode(p); }
            return chars;
        }

        /// <summary>Replaces the content of <paramref name="s"/> with <paramref name="chars"/>.</summary>
        public static void Load(SecureString s, char[] chars)
        {
            s.Clear();
            if (chars == null) return;
            for (int i = 0; i < chars.Length; i++) s.AppendChar(chars[i]);
        }

        /// <summary>
        /// Hands the content to <paramref name="use"/> as an unmanaged UTF-16 buffer and zeroes
        /// it afterwards. For drawing and the clipboard, which take pointers anyway.
        /// </summary>
        public static void Unprotect(SecureString s, Action<IntPtr, int> use)
        {
            IntPtr p = Marshal.SecureStringToGlobalAllocUnicode(s);
            try { use(p, s.Length); }
            finally { Marshal.ZeroFreeGlobalAllocUnicode(p); }
        }
    }

    /// <summary>
    /// The clipboard through the Win32 API, so that a password goes from a wiped buffer straight
    /// into clipboard memory without ever becoming a String (WinForms' Clipboard takes and
    /// returns Strings only).
    /// </summary>
    internal static class NativeClipboard
    {
        private const uint CF_UNICODETEXT = 13;
        private const uint GMEM_MOVEABLE = 0x0002;

        [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool CloseClipboard();
        [DllImport("user32.dll", SetLastError = true)] private static extern bool EmptyClipboard();
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetClipboardData(uint format, IntPtr mem);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormat(string name);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalLock(IntPtr mem);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalUnlock(IntPtr mem);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalFree(IntPtr mem);
        [DllImport("kernel32.dll")] private static extern UIntPtr GlobalSize(IntPtr mem);

        /// <summary>
        /// Puts <paramref name="length"/> UTF-16 characters from unmanaged memory on the clipboard,
        /// marked as excluded from clipboard history, cloud sync and monitoring tools. Returns the
        /// clipboard sequence number afterwards, so the caller can later clear only its own copy.
        /// </summary>
        public static uint SetSecret(IntPtr owner, IntPtr text, int length)
        {
            Open(owner);
            try
            {
                if (!EmptyClipboard()) throw new InvalidOperationException("The clipboard could not be emptied.");

                IntPtr mem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)(uint)((length + 1) * 2));
                if (mem == IntPtr.Zero) throw new OutOfMemoryException();
                IntPtr dst = GlobalLock(mem);
                byte[] zero = new byte[2];
                try
                {
                    CopyMemory(dst, text, length * 2);
                    Marshal.Copy(zero, 0, dst + length * 2, 2);
                }
                finally { GlobalUnlock(mem); }
                if (SetClipboardData(CF_UNICODETEXT, mem) == IntPtr.Zero)
                {
                    ZeroGlobal(mem);
                    GlobalFree(mem);
                    throw new InvalidOperationException("The clipboard refused the data.");
                }

                // The documented opt-outs: no clipboard history, no cloud clipboard, no
                // clipboard monitors. Their content only needs to exist (a DWORD 0).
                foreach (string format in new[] { "ExcludeClipboardContentFromMonitorProcessing",
                                                  "CanIncludeInClipboardHistory",
                                                  "CanUploadToCloudClipboard" })
                {
                    IntPtr flag = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)4u);
                    IntPtr q = GlobalLock(flag);
                    Marshal.WriteInt32(q, 0);
                    GlobalUnlock(flag);
                    if (SetClipboardData(RegisterClipboardFormat(format), flag) == IntPtr.Zero) GlobalFree(flag);
                }
            }
            finally { CloseClipboard(); }
            return GetClipboardSequenceNumber();
        }

        /// <summary>Puts a pinned character buffer on the clipboard; see <see cref="SetSecret(IntPtr,IntPtr,int)"/>.</summary>
        public static uint SetSecret(IntPtr owner, char[] chars)
        {
            GCHandle h = GCHandle.Alloc(chars, GCHandleType.Pinned);
            try { return SetSecret(owner, h.AddrOfPinnedObject(), chars.Length); }
            finally { h.Free(); }
        }

        /// <summary>Empties the clipboard if nothing has been put on it since <paramref name="sequence"/>.</summary>
        public static void ClearIfUnchanged(IntPtr owner, uint sequence)
        {
            if (sequence == 0 || GetClipboardSequenceNumber() != sequence) return;
            try
            {
                Open(owner);
                try { EmptyClipboard(); } finally { CloseClipboard(); }
            }
            catch (InvalidOperationException) { }   // someone else holds it: they wrote over ours anyway
        }

        /// <summary>Unicode text on the clipboard as a pinned buffer (caller frees), or an empty buffer.</summary>
        public static char[] GetText(IntPtr owner)
        {
            Open(owner);
            try
            {
                IntPtr mem = GetClipboardData(CF_UNICODETEXT);
                if (mem == IntPtr.Zero) return SecretMemory.Chars(0);
                IntPtr src = GlobalLock(mem);
                if (src == IntPtr.Zero) return SecretMemory.Chars(0);
                try
                {
                    int max = (int)((ulong)GlobalSize(mem) / 2);
                    int n = 0;
                    while (n < max && Marshal.ReadInt16(src, n * 2) != 0) n++;
                    char[] chars = SecretMemory.Chars(n);
                    Marshal.Copy(src, chars, 0, n);
                    return chars;
                }
                finally { GlobalUnlock(mem); }
            }
            finally { CloseClipboard(); }
        }

        private static void Open(IntPtr owner)
        {
            // Another process may hold the clipboard for a moment.
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (OpenClipboard(owner)) return;
                Thread.Sleep(20);
            }
            throw new InvalidOperationException("The clipboard is in use by another program.");
        }

        private static void CopyMemory(IntPtr dst, IntPtr src, int bytes)
        {
            for (int i = 0; i < bytes; i++) Marshal.WriteByte(dst, i, Marshal.ReadByte(src, i));
        }

        private static void ZeroGlobal(IntPtr mem)
        {
            IntPtr p = GlobalLock(mem);
            if (p == IntPtr.Zero) return;
            int n = (int)(ulong)GlobalSize(mem);
            for (int i = 0; i < n; i++) Marshal.WriteByte(p, i, 0);
            GlobalUnlock(mem);
        }
    }

    /// <summary>
    /// Password input that never holds its content as a String.
    ///
    /// A TextBox cannot do that: its Text property is a String, the native edit control keeps a
    /// plain copy, and every read produces another unwipeable String. This control keeps the
    /// characters in a <see cref="SecureString"/> (encrypted in memory), takes keystrokes one
    /// char at a time, and draws the plain text — when it is shown at all — with GDI straight
    /// from an unmanaged buffer that is zeroed right after. A monospaced font keeps the drawing
    /// metrics from saying anything about the characters.
    ///
    /// Editing: typing, Backspace, Delete, arrows, Home/End, Ctrl+A, Ctrl+V. Copying out of the
    /// field is left to the app's copy button, which uses <see cref="NativeClipboard"/>.
    /// </summary>
    internal sealed class MetroSecureField : Control
    {
        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }

        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] private static extern int SetTextColor(IntPtr hdc, int color);
        [DllImport("gdi32.dll")] private static extern int IntersectClipRect(IntPtr hdc, int l, int t, int r, int b);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool ExtTextOutW(IntPtr hdc, int x, int y, uint options, IntPtr rect, IntPtr text, uint count, IntPtr dx);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetTextExtentPoint32W(IntPtr hdc, IntPtr text, int count, out SIZE size);

        private static readonly Font PasswordFont = new Font("Consolas", 10.5F);
        private const char Bullet = '●';

        private readonly SecureString value = new SecureString();
        private int caret;
        private bool allSelected;
        private bool masked = true;
        private string cue;
        private int scroll;
        private IntPtr hFont;

        /// <summary>Raised after every change of the content.</summary>
        public event EventHandler SecretChanged;

        public MetroSecureField()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable | ControlStyles.StandardClick, true);
            TabStop = true;
            BackColor = Theme.Window;
            Cursor = Cursors.IBeam;
            Font = PasswordFont;
            ImeMode = ImeMode.Disable;
            AccessibleRole = AccessibleRole.Text;
            AccessibleName = "Password";
        }

        public int Length { get { return value.Length; } }

        public bool Masked
        {
            get { return masked; }
            set { masked = value; Invalidate(); }
        }

        /// <summary>Grey hint shown while the field is empty.</summary>
        public string Cue
        {
            get { return cue; }
            set { cue = value; Invalidate(); }
        }

        /// <summary>The content as a pinned buffer; release it with <see cref="SecretMemory.Free"/>.</summary>
        public char[] ToChars() { return Secrets.ToChars(value); }

        /// <summary>Replaces the content. The caller still owns and frees <paramref name="chars"/>.</summary>
        public void SetChars(char[] chars)
        {
            Secrets.Load(value, chars);
            caret = value.Length;
            allSelected = false;
            Changed();
        }

        public void ClearSecret()
        {
            value.Clear();
            caret = 0;
            allSelected = false;
            scroll = 0;
            Changed();
        }

        /// <summary>Puts the content on the clipboard without a String in between; returns the sequence number.</summary>
        public uint CopyToClipboard(IntPtr owner)
        {
            uint seq = 0;
            Secrets.Unprotect(value, (p, n) => { seq = NativeClipboard.SetSecret(owner, p, n); });
            return seq;
        }

        private void Changed()
        {
            Invalidate();
            EventHandler h = SecretChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        // ------------------------------------------------------------- editing --

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left: case Keys.Right: case Keys.Home: case Keys.End:
                case Keys.Delete: case Keys.Back:
                    return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            bool handled = true;
            if (e.Control && e.KeyCode == Keys.A) { allSelected = value.Length > 0; caret = value.Length; Invalidate(); }
            else if (e.Control && e.KeyCode == Keys.V) Paste();
            else if (e.KeyCode == Keys.Back) Erase(true);
            else if (e.KeyCode == Keys.Delete) Erase(false);
            else if (e.KeyCode == Keys.Left) MoveCaret(caret - 1);
            else if (e.KeyCode == Keys.Right) MoveCaret(caret + 1);
            else if (e.KeyCode == Keys.Home) MoveCaret(0);
            else if (e.KeyCode == Keys.End) MoveCaret(value.Length);
            else handled = false;
            if (handled) { e.Handled = true; e.SuppressKeyPress = true; }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            char c = e.KeyChar;
            if (c < 32 || c > 126) return;   // printable ASCII only, the cipher's alphabet
            if (allSelected) { value.Clear(); caret = 0; allSelected = false; }
            value.InsertAt(caret++, c);
            e.Handled = true;
            Changed();
        }

        private void MoveCaret(int to)
        {
            allSelected = false;
            caret = Math.Max(0, Math.Min(value.Length, to));
            Invalidate();
        }

        private void Erase(bool before)
        {
            if (allSelected) { ClearSecret(); return; }
            if (before && caret > 0) { value.RemoveAt(--caret); Changed(); }
            else if (!before && caret < value.Length) { value.RemoveAt(caret); Changed(); }
        }

        private void Paste()
        {
            char[] pasted;
            try { pasted = NativeClipboard.GetText(Handle); }
            catch (InvalidOperationException) { return; }
            try
            {
                if (allSelected) { value.Clear(); caret = 0; allSelected = false; }
                for (int i = 0; i < pasted.Length; i++)
                    if (pasted[i] >= 32 && pasted[i] <= 126) value.InsertAt(caret++, pasted[i]);
            }
            finally { SecretMemory.Free(pasted); }
            Changed();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            allSelected = false;
            caret = HitTest(e.X);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); allSelected = false; Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) value.Dispose();
            if (hFont != IntPtr.Zero) { DeleteObject(hFont); hFont = IntPtr.Zero; }
            base.Dispose(disposing);
        }

        // ------------------------------------------------------------- drawing --

        private int Pad { get { return Theme.S(10); } }

        /// <summary>
        /// Runs <paramref name="use"/> with the displayed text as an unmanaged buffer: bullets
        /// when masked, otherwise the real characters, zeroed again afterwards.
        /// </summary>
        private void WithShownText(Action<IntPtr, int> use)
        {
            if (!masked) { Secrets.Unprotect(value, use); return; }
            IntPtr p = Marshal.StringToHGlobalUni(new string(Bullet, value.Length));
            try { use(p, value.Length); }
            finally { Marshal.FreeHGlobal(p); }
        }

        private int Extent(IntPtr hdc, IntPtr text, int count)
        {
            if (count <= 0) return 0;
            SIZE s;
            GetTextExtentPoint32W(hdc, text, count, out s);
            return s.cx;
        }

        private IntPtr FontHandle
        {
            get
            {
                if (hFont == IntPtr.Zero) hFont = Font.ToHfont();
                return hFont;
            }
        }

        private int HitTest(int x)
        {
            int result = value.Length;
            if (value.Length == 0) return 0;
            using (Graphics g = CreateGraphics())
            {
                IntPtr hdc = g.GetHdc();
                IntPtr old = SelectObject(hdc, FontHandle);
                try
                {
                    WithShownText((p, n) =>
                    {
                        int target = x - Pad + scroll;
                        result = n;
                        for (int i = 0; i < n; i++)
                        {
                            int left = Extent(hdc, p, i), right = Extent(hdc, p, i + 1);
                            if (target < (left + right) / 2) { result = i; break; }
                        }
                    });
                }
                finally
                {
                    SelectObject(hdc, old);
                    g.ReleaseHdc(hdc);
                }
            }
            return result;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            using (Pen p = new Pen(Theme.Line))
                g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);

            bool focused = Focused;
            int thickness = focused ? Theme.S(2) : 1;
            using (SolidBrush b = new SolidBrush(focused ? Theme.Accent : Theme.FieldLine))
                g.FillRectangle(b, 0, Height - thickness, Width, thickness);

            int avail = Math.Max(1, Width - 2 * Pad);
            int textHeight = TextRenderer.MeasureText("Ag", Font).Height;
            int top = (Height - textHeight) / 2;

            if (value.Length == 0)
            {
                if (!string.IsNullOrEmpty(cue))
                    TextRenderer.DrawText(g, cue, Theme.Body, new Rectangle(Pad, 0, avail, Height), Theme.TextDisabled,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                scroll = 0;
                if (focused) DrawCaret(g, Pad, top, textHeight);
                return;
            }

            int caretX = 0, total = 0;
            IntPtr hdc = g.GetHdc();
            IntPtr old = SelectObject(hdc, FontHandle);
            try
            {
                WithShownText((p, n) =>
                {
                    caretX = Extent(hdc, p, caret);
                    total = Extent(hdc, p, n);
                });

                // Keep the caret inside the visible part.
                if (caretX - scroll > avail - 2) scroll = caretX - avail + 2;
                if (caretX - scroll < 0) scroll = caretX;
                if (total - scroll < avail) scroll = Math.Max(0, total - avail + 2);
            }
            finally
            {
                SelectObject(hdc, old);
                g.ReleaseHdc(hdc);
            }

            if (allSelected)
            {
                using (SolidBrush b = new SolidBrush(Theme.AccentSoft))
                    g.FillRectangle(b, Pad + Math.Max(0, -scroll), top, Math.Min(avail, total - scroll), textHeight);
            }

            hdc = g.GetHdc();
            old = SelectObject(hdc, FontHandle);
            try
            {
                SetBkMode(hdc, 1);   // TRANSPARENT
                SetTextColor(hdc, ColorTranslator.ToWin32(Enabled ? Theme.Text : Theme.TextDisabled));
                IntersectClipRect(hdc, Pad, 0, Pad + avail, Height);
                WithShownText((p, n) => ExtTextOutW(hdc, Pad - scroll, top, 0, IntPtr.Zero, p, (uint)n, IntPtr.Zero));
            }
            finally
            {
                SelectObject(hdc, old);
                g.ReleaseHdc(hdc);
            }

            if (focused) DrawCaret(g, Pad + caretX - scroll, top, textHeight);
        }

        private static void DrawCaret(Graphics g, int x, int top, int height)
        {
            using (Pen p = new Pen(Theme.Text))
                g.DrawLine(p, x, top, x, top + height);
        }
    }
}
