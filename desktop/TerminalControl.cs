using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace CoreX {
    internal sealed class TerminalControl : Control {
        #region Win32 ConPTY
        [StructLayout(LayoutKind.Sequential)] struct COORD { public short X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SECURITY_ATTRIBUTES { public int nLength; public IntPtr lpSecurityDescriptor; public int bInheritHandle; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUPINFO {
            public int cb; public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }
        [StructLayout(LayoutKind.Sequential)] struct STARTUPINFOEX { public STARTUPINFO StartupInfo; public IntPtr lpAttributeList; }
        [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CreatePipe(out SafeFileHandle hReadPipe, out SafeFileHandle hWritePipe, ref SECURITY_ATTRIBUTES lpPipeAttributes, int nSize);
        [DllImport("kernel32.dll", SetLastError = true)] static extern int CreatePseudoConsole(COORD size, SafeFileHandle hInput, SafeFileHandle hOutput, uint dwFlags, out IntPtr phPC);
        [DllImport("kernel32.dll", SetLastError = true)] static extern int ResizePseudoConsole(IntPtr hPC, COORD size);
        [DllImport("kernel32.dll")] static extern void ClosePseudoConsole(IntPtr hPC);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr lpAttributeList, int dwAttributeCount, int dwFlags, ref IntPtr lpSize);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr lpAttributeList, uint dwFlags, IntPtr Attribute, IntPtr lpValue, IntPtr cbSize, IntPtr lpPreviousValue, IntPtr lpReturnSize);
        [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr lpAttributeList);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CreateProcessW(string lpApplicationName, StringBuilder lpCommandLine, IntPtr lpProcessAttributes, IntPtr lpThreadAttributes, bool bInheritHandles, uint dwCreationFlags, IntPtr lpEnvironment, string lpCurrentDirectory, ref STARTUPINFOEX lpStartupInfo, out PROCESS_INFORMATION lpProcessInformation);
        [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int nStdHandle);
        [DllImport("kernel32.dll")] static extern bool SetStdHandle(int nStdHandle, IntPtr hHandle);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr hObject);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);
        #endregion

        struct Cell {
            public char Ch;
            public int Fg, Bg; // -1 = default, >=0 = ARGB
            public byte Attrs; // 1=bold, 2=underline, 4=inverse
        }

        enum ParseState { Normal, Esc, Csi, Osc, OscEsc, Charset }

        static readonly Color[] Ansi16 = {
            Color.FromArgb(20, 24, 28), Color.FromArgb(215, 85, 85), Color.FromArgb(95, 200, 120), Color.FromArgb(230, 195, 90),
            Color.FromArgb(95, 165, 245), Color.FromArgb(205, 120, 225), Color.FromArgb(90, 205, 210), Color.FromArgb(220, 225, 230),
            Color.FromArgb(115, 125, 135), Color.FromArgb(250, 120, 120), Color.FromArgb(135, 235, 155), Color.FromArgb(250, 220, 125),
            Color.FromArgb(135, 195, 255), Color.FromArgb(235, 160, 250), Color.FromArgb(130, 235, 240), Color.FromArgb(250, 250, 252)
        };

        readonly object screenLock = new object();
        readonly System.Windows.Forms.Timer repaintTimer = new System.Windows.Forms.Timer { Interval = 16 };
        readonly List<Cell[]> scrollback = new List<Cell[]>();
        readonly StringBuilder csiBuf = new StringBuilder();
        readonly StringBuilder oscBuf = new StringBuilder();
        readonly Decoder utf8 = Encoding.UTF8.GetDecoder();

        Cell[] cells;
        Cell[] savedMainCells;
        int cols = 100, rows = 30, cx, cy, scrollTop, scrollBot = 29, savedCx, savedCy, savedMainCx, savedMainCy, scrollOffset;
        int curFg = -1, curBg = -1;
        byte curAttrs;
        bool pendingWrap, altScreen, appCursor, bracketedPaste, cursorVisible = true, dark = true, disposed;
        bool selecting;
        Point selA = new Point(-1, -1), selB = new Point(-1, -1);
        ParseState pstate = ParseState.Normal;
        int dirty;
        int cellW = 8, cellH = 18;
        bool suppressNextChar;

        IntPtr hpcon, hProc, hThread;
        FileStream ptyIn, ptyOut;
        Thread readThread;

        public event Action<string> TitleChanged;
        public event Action<int> ProcessExited;
        public bool IsRunning { get { return hProc != IntPtr.Zero && WaitForSingleObject(hProc, 0) != 0; } }

        public TerminalControl(bool darkTheme = true) {
            dark = darkTheme;
            DoubleBuffered = true;
            TabStop = true;
            AllowDrop = true;
            Cursor = Cursors.IBeam;
            Font = new Font("Consolas", 10.5f);
            cells = new Cell[cols * rows];
            ClearCells(cells, 0, cells.Length);
            MeasureCell();
            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += (s, e) => {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;
                var quoted = new StringBuilder();
                foreach (string f in files) {
                    if (quoted.Length > 0) quoted.Append(' ');
                    quoted.Append('\'').Append(f.Replace("'", "'\\''")).Append('\'');
                }
                SendText(quoted.ToString());
                Focus();
            };
            repaintTimer.Tick += (s, e) => {
                if (Interlocked.Exchange(ref dirty, 0) != 0) Invalidate();
            };
            repaintTimer.Start();
            SetTheme(darkTheme);
        }

        public void SetTheme(bool darkTheme) {
            dark = darkTheme;
            BackColor = dark ? Color.FromArgb(14, 19, 24) : Color.FromArgb(250, 251, 252);
            ForeColor = dark ? Color.FromArgb(224, 232, 236) : Color.FromArgb(24, 34, 40);
            Invalidate();
        }

        void MeasureCell() {
            using (var g = CreateGraphics()) {
                var sz = TextRenderer.MeasureText(g, "MMMMMMMMMM", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                cellW = Math.Max(6, (int)Math.Round(sz.Width / 10.0));
                cellH = Math.Max(12, sz.Height + 2);
            }
        }

        static readonly object stdLock = new object();

        public void Start(string exe, params string[] args) {
            StopProcess();
            var sa = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf(typeof(SECURITY_ATTRIBUTES)), bInheritHandle = 0 };
            SafeFileHandle inR, inW, outR, outW;
            if (!CreatePipe(out inR, out inW, ref sa, 0) || !CreatePipe(out outR, out outW, ref sa, 0))
                throw new IOException("CreatePipe failed: " + Marshal.GetLastWin32Error());

            UpdateGridSize();
            var coord = new COORD { X = (short)cols, Y = (short)rows };
            int hr = CreatePseudoConsole(coord, inR, outW, 0, out hpcon);
            inR.Dispose(); outW.Dispose();
            if (hr != 0) {
                inW.Dispose(); outR.Dispose();
                throw new IOException("CreatePseudoConsole failed: 0x" + hr.ToString("X"));
            }

            ptyIn = new FileStream(inW, FileAccess.Write, 4096, false);
            ptyOut = new FileStream(outR, FileAccess.Read, 4096, false);

            IntPtr attrSize = IntPtr.Zero;
            InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref attrSize);
            IntPtr attrBuf = Marshal.AllocHGlobal(attrSize);
            try {
                if (!InitializeProcThreadAttributeList(attrBuf, 1, 0, ref attrSize) ||
                    !UpdateProcThreadAttribute(attrBuf, 0, (IntPtr)0x00020016, hpcon, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero))
                    throw new IOException("UpdateProcThreadAttribute failed: " + Marshal.GetLastWin32Error());

                var si = new STARTUPINFOEX { lpAttributeList = attrBuf };
                si.StartupInfo.cb = Marshal.SizeOf(typeof(STARTUPINFOEX));
                var cmd = new StringBuilder(Platform.Quote(exe) + (args.Length > 0 ? " " + Platform.Join(args) : ""));
                PROCESS_INFORMATION pi;
                bool ok;
                // Clear inherited stdio handles around CreateProcessW so redirected callers never hijack ConPTY output.
                lock (stdLock) {
                    IntPtr hIn = GetStdHandle(-10), hOut = GetStdHandle(-11), hErr = GetStdHandle(-12);
                    try {
                        SetStdHandle(-10, IntPtr.Zero); SetStdHandle(-11, IntPtr.Zero); SetStdHandle(-12, IntPtr.Zero);
                        ok = CreateProcessW(exe, cmd, IntPtr.Zero, IntPtr.Zero, false, 0x00080000, IntPtr.Zero, Path.GetDirectoryName(exe), ref si, out pi);
                    } finally {
                        SetStdHandle(-10, hIn); SetStdHandle(-11, hOut); SetStdHandle(-12, hErr);
                    }
                }
                if (!ok) throw new IOException("CreateProcessW failed: " + Marshal.GetLastWin32Error());

                hProc = pi.hProcess;
                hThread = pi.hThread;
            } finally {
                DeleteProcThreadAttributeList(attrBuf);
                Marshal.FreeHGlobal(attrBuf);
            }

            readThread = new Thread(ReadLoop) { IsBackground = true };
            readThread.Start();
        }

        void ReadLoop() {
            byte[] buf = new byte[8192];
            char[] ch = new char[8192];
            try {
                while (!disposed && ptyOut != null) {
                    int n = ptyOut.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    int ccount = utf8.GetChars(buf, 0, n, ch, 0, false);
                    if (ccount > 0) {
                        lock (screenLock) {
                            FeedChars(ch, ccount);
                        }
                        Interlocked.Exchange(ref dirty, 1);
                    }
                }
            } catch {}
            int exitCode = 0;
            if (hProc != IntPtr.Zero) {
                WaitForSingleObject(hProc, 500);
                uint code;
                if (GetExitCodeProcess(hProc, out code)) exitCode = (int)code;
            }
            if (!disposed) {
                try {
                    BeginInvoke((Action)(() => {
                        WriteNotice("\r\n[Session exited with code " + exitCode + "]\r\n");
                        if (ProcessExited != null) ProcessExited(exitCode);
                    }));
                } catch {}
            }
        }

        public void WriteNotice(string text) {
            lock (screenLock) {
                var arr = text.ToCharArray();
                FeedChars(arr, arr.Length);
            }
            Interlocked.Exchange(ref dirty, 1);
        }

        public void SendText(string text) {
            if (String.IsNullOrEmpty(text) || ptyIn == null) return;
            SendBytes(Encoding.UTF8.GetBytes(text));
        }

        void SendBytes(byte[] data) {
            if (ptyIn == null || data.Length == 0) return;
            try { ptyIn.Write(data, 0, data.Length); ptyIn.Flush(); } catch {}
        }

        public void PasteClipboard() {
            if (!Clipboard.ContainsText()) return;
            string text = Clipboard.GetText().Replace("\r\n", "\r").Replace("\n", "\r");
            if (bracketedPaste) text = "\x1b[200~" + text + "\x1b[201~";
            SendText(text);
        }

        public void CopySelection() {
            string text = GetSelectedText();
            if (!String.IsNullOrEmpty(text)) { Clipboard.SetText(text); selA = selB = new Point(-1, -1); Invalidate(); }
        }

        public void ClearScreen() {
            lock (screenLock) {
                scrollback.Clear();
                scrollOffset = 0;
                ClearCells(cells, 0, cells.Length);
                cx = cy = 0; pendingWrap = false;
            }
            SendText("\x0c");
            Invalidate();
        }

        public string GetVisibleText() {
            lock (screenLock) {
                var sb = new StringBuilder();
                for (int r = 0; r < rows; r++) {
                    int end = cols - 1;
                    while (end >= 0 && (cells[r * cols + end].Ch == '\0' || cells[r * cols + end].Ch == ' ')) end--;
                    for (int c = 0; c <= end; c++) sb.Append(cells[r * cols + c].Ch == '\0' ? ' ' : cells[r * cols + c].Ch);
                    sb.Append('\n');
                }
                return sb.ToString();
            }
        }

        string GetSelectedText() {
            if (selA.X < 0 || selB.X < 0) return "";
            Point p1 = selA, p2 = selB;
            if (p1.Y > p2.Y || (p1.Y == p2.Y && p1.X > p2.X)) { var t = p1; p1 = p2; p2 = t; }
            lock (screenLock) {
                var sb = new StringBuilder();
                for (int r = p1.Y; r <= p2.Y; r++) {
                    Cell[] row = GetDisplayRow(r);
                    if (row == null) continue;
                    int c0 = r == p1.Y ? Math.Max(0, p1.X) : 0;
                    int c1 = r == p2.Y ? Math.Min(cols - 1, p2.X) : cols - 1;
                    var line = new StringBuilder();
                    for (int c = c0; c <= c1; c++) line.Append(row[c].Ch == '\0' ? ' ' : row[c].Ch);
                    sb.Append(line.ToString().TrimEnd());
                    if (r < p2.Y) sb.AppendLine();
                }
                return sb.ToString();
            }
        }

        #region Terminal Grid & VT Parser
        void ClearCells(Cell[] target, int start, int count) {
            var blank = new Cell { Ch = ' ', Fg = curFg, Bg = curBg, Attrs = 0 };
            for (int i = 0; i < count; i++) target[start + i] = blank;
        }

        void UpdateGridSize() {
            int pad = 8;
            int newCols = Math.Max(20, (ClientSize.Width - pad * 2) / Math.Max(1, cellW));
            int newRows = Math.Max(5, (ClientSize.Height - pad * 2) / Math.Max(1, cellH));
            lock (screenLock) {
                if (newCols == cols && newRows == rows) return;
                var next = new Cell[newCols * newRows];
                ClearCells(next, 0, next.Length);
                int copyR = Math.Min(rows, newRows), copyC = Math.Min(cols, newCols);
                for (int r = 0; r < copyR; r++)
                    Array.Copy(cells, r * cols, next, r * newCols, copyC);
                cells = next;
                cols = newCols; rows = newRows;
                cx = Math.Min(cx, cols - 1); cy = Math.Min(cy, rows - 1);
                scrollTop = 0; scrollBot = rows - 1; pendingWrap = false;
            }
            if (hpcon != IntPtr.Zero) ResizePseudoConsole(hpcon, new COORD { X = (short)newCols, Y = (short)newRows });
            Invalidate();
        }

        void ScrollUp(int top, int bot, int n) {
            n = Math.Min(n, bot - top + 1);
            if (!altScreen && top == 0 && bot == rows - 1) {
                for (int i = 0; i < n; i++) {
                    var line = new Cell[cols];
                    Array.Copy(cells, i * cols, line, 0, cols);
                    scrollback.Add(line);
                    if (scrollback.Count > 4000) scrollback.RemoveAt(0);
                }
            }
            for (int r = top; r <= bot - n; r++)
                Array.Copy(cells, (r + n) * cols, cells, r * cols, cols);
            ClearCells(cells, (bot - n + 1) * cols, n * cols);
        }

        void ScrollDown(int top, int bot, int n) {
            n = Math.Min(n, bot - top + 1);
            for (int r = bot; r >= top + n; r--)
                Array.Copy(cells, (r - n) * cols, cells, r * cols, cols);
            ClearCells(cells, top * cols, n * cols);
        }

        void FeedChars(char[] buf, int count) {
            for (int i = 0; i < count; i++) {
                char c = buf[i];
                switch (pstate) {
                case ParseState.Normal:
                    if (c == '\x1b') { pstate = ParseState.Esc; }
                    else if (c == '\r') { cx = 0; pendingWrap = false; }
                    else if (c == '\n' || c == '\x0b' || c == '\x0c') { LineFeed(); }
                    else if (c == '\b') { if (cx > 0) cx--; pendingWrap = false; }
                    else if (c == '\t') { int next = Math.Min(cols - 1, ((cx / 8) + 1) * 8); cx = next; pendingWrap = false; }
                    else if (c == '\x07') {}
                    else if (c >= ' ') { PutChar(c); }
                    break;
                case ParseState.Esc:
                    if (c == '[') { csiBuf.Clear(); pstate = ParseState.Csi; }
                    else if (c == ']') { oscBuf.Clear(); pstate = ParseState.Osc; }
                    else if (c == '(' || c == ')' || c == '*' || c == '+') { pstate = ParseState.Charset; }
                    else {
                        if (c == 'M') { if (cy == scrollTop) ScrollDown(scrollTop, scrollBot, 1); else if (cy > 0) cy--; }
                        else if (c == 'D') { LineFeed(); }
                        else if (c == 'E') { cx = 0; LineFeed(); }
                        else if (c == '7') { savedCx = cx; savedCy = cy; }
                        else if (c == '8') { cx = Math.Min(savedCx, cols - 1); cy = Math.Min(savedCy, rows - 1); }
                        else if (c == 'c') { curFg = curBg = -1; curAttrs = 0; ClearCells(cells, 0, cells.Length); cx = cy = 0; }
                        pstate = ParseState.Normal;
                    }
                    break;
                case ParseState.Charset: pstate = ParseState.Normal; break;
                case ParseState.Csi:
                    if (c >= '@' && c <= '~') { HandleCsi(csiBuf.ToString(), c); pstate = ParseState.Normal; }
                    else csiBuf.Append(c);
                    break;
                case ParseState.Osc:
                    if (c == '\x07') { HandleOsc(oscBuf.ToString()); pstate = ParseState.Normal; }
                    else if (c == '\x1b') { pstate = ParseState.OscEsc; }
                    else oscBuf.Append(c);
                    break;
                case ParseState.OscEsc:
                    if (c == '\\') { HandleOsc(oscBuf.ToString()); pstate = ParseState.Normal; }
                    else { oscBuf.Append('\x1b').Append(c); pstate = ParseState.Osc; }
                    break;
                }
            }
        }

        void LineFeed() {
            pendingWrap = false;
            if (cy == scrollBot) ScrollUp(scrollTop, scrollBot, 1);
            else if (cy < rows - 1) cy++;
            scrollOffset = 0;
        }

        void PutChar(char c) {
            if (pendingWrap) { cx = 0; LineFeed(); }
            cells[cy * cols + cx] = new Cell { Ch = c, Fg = curFg, Bg = curBg, Attrs = curAttrs };
            if (cx == cols - 1) pendingWrap = true; else cx++;
            scrollOffset = 0;
        }

        void HandleOsc(string s) {
            if ((s.StartsWith("0;") || s.StartsWith("2;")) && TitleChanged != null) {
                string t = s.Substring(2);
                try { BeginInvoke((Action)(() => TitleChanged(t))); } catch {}
            }
        }

        static int[] ParseParams(string raw) {
            if (String.IsNullOrEmpty(raw)) return new[] { 0 };
            var parts = raw.Split(';');
            var res = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++) int.TryParse(parts[i], out res[i]);
            return res;
        }

        void HandleCsi(string raw, char cmd) {
            bool priv = raw.StartsWith("?");
            string clean = priv ? raw.Substring(1) : raw;
            if (clean.StartsWith(">") || clean.StartsWith("!")) return;
            var p = ParseParams(clean);
            int p0 = p[0];
            int n1 = Math.Max(1, p0);

            if (priv) {
                foreach (int mode in p) {
                    bool set = cmd == 'h';
                    if (mode == 1) appCursor = set;
                    else if (mode == 25) cursorVisible = set;
                    else if (mode == 2004) bracketedPaste = set;
                    else if (mode == 1049 || mode == 47 || mode == 1047) SwitchAltScreen(set);
                }
                return;
            }

            switch (cmd) {
            case 'A': cy = Math.Max(scrollTop, cy - n1); pendingWrap = false; break;
            case 'B': cy = Math.Min(scrollBot, cy + n1); pendingWrap = false; break;
            case 'C': cx = Math.Min(cols - 1, cx + n1); pendingWrap = false; break;
            case 'D': cx = Math.Max(0, cx - n1); pendingWrap = false; break;
            case 'E': cx = 0; cy = Math.Min(scrollBot, cy + n1); pendingWrap = false; break;
            case 'F': cx = 0; cy = Math.Max(scrollTop, cy - n1); pendingWrap = false; break;
            case 'G': cx = Math.Max(0, Math.Min(cols - 1, n1 - 1)); pendingWrap = false; break;
            case 'd': cy = Math.Max(0, Math.Min(rows - 1, n1 - 1)); pendingWrap = false; break;
            case 'H': case 'f':
                int r = (p.Length >= 1 && p[0] > 0) ? p[0] : 1;
                int c = (p.Length >= 2 && p[1] > 0) ? p[1] : 1;
                cy = Math.Max(0, Math.Min(rows - 1, r - 1));
                cx = Math.Max(0, Math.Min(cols - 1, c - 1));
                pendingWrap = false; break;
            case 'J':
                if (p0 == 0) ClearCells(cells, cy * cols + cx, cells.Length - (cy * cols + cx));
                else if (p0 == 1) ClearCells(cells, 0, cy * cols + cx + 1);
                else if (p0 == 2 || p0 == 3) { ClearCells(cells, 0, cells.Length); if (p0 == 3) scrollback.Clear(); }
                break;
            case 'K':
                if (p0 == 0) ClearCells(cells, cy * cols + cx, cols - cx);
                else if (p0 == 1) ClearCells(cells, cy * cols, cx + 1);
                else if (p0 == 2) ClearCells(cells, cy * cols, cols);
                break;
            case 'L': if (cy >= scrollTop && cy <= scrollBot) ScrollDown(cy, scrollBot, n1); break;
            case 'M': if (cy >= scrollTop && cy <= scrollBot) ScrollUp(cy, scrollBot, n1); break;
            case 'S': ScrollUp(scrollTop, scrollBot, n1); break;
            case 'T': ScrollDown(scrollTop, scrollBot, n1); break;
            case 'P':
                int del = Math.Min(n1, cols - cx);
                Array.Copy(cells, cy * cols + cx + del, cells, cy * cols + cx, cols - cx - del);
                ClearCells(cells, cy * cols + cols - del, del);
                break;
            case '@':
                int ins = Math.Min(n1, cols - cx);
                Array.Copy(cells, cy * cols + cx, cells, cy * cols + cx + ins, cols - cx - ins);
                ClearCells(cells, cy * cols + cx, ins);
                break;
            case 'X': ClearCells(cells, cy * cols + cx, Math.Min(n1, cols - cx)); break;
            case 'r':
                int top = (p.Length >= 1 && p[0] > 0) ? p[0] - 1 : 0;
                int bot = (p.Length >= 2 && p[1] > 0) ? p[1] - 1 : rows - 1;
                if (top < bot && bot < rows) { scrollTop = top; scrollBot = bot; } else { scrollTop = 0; scrollBot = rows - 1; }
                cx = 0; cy = scrollTop; pendingWrap = false; break;
            case 's': savedCx = cx; savedCy = cy; break;
            case 'u': cx = Math.Min(savedCx, cols - 1); cy = Math.Min(savedCy, rows - 1); break;
            case 'n':
                if (p0 == 6) SendBytes(Encoding.ASCII.GetBytes(String.Format("\x1b[{0};{1}R", cy + 1, cx + 1)));
                else if (p0 == 5) SendBytes(Encoding.ASCII.GetBytes("\x1b[0n"));
                break;
            case 'm': ApplySgr(p); break;
            }
        }

        void SwitchAltScreen(bool enter) {
            if (enter == altScreen) return;
            if (enter) {
                savedMainCells = (Cell[])cells.Clone();
                savedMainCx = cx; savedMainCy = cy;
                ClearCells(cells, 0, cells.Length);
                cx = cy = 0; altScreen = true; scrollOffset = 0;
            } else {
                if (savedMainCells != null && savedMainCells.Length == cells.Length)
                    Array.Copy(savedMainCells, cells, cells.Length);
                cx = Math.Min(savedMainCx, cols - 1); cy = Math.Min(savedMainCy, rows - 1);
                altScreen = false; savedMainCells = null;
            }
            scrollTop = 0; scrollBot = rows - 1; pendingWrap = false;
        }

        void ApplySgr(int[] p) {
            for (int i = 0; i < p.Length; i++) {
                int v = p[i];
                if (v == 0) { curFg = curBg = -1; curAttrs = 0; }
                else if (v == 1) curAttrs |= 1;
                else if (v == 4) curAttrs |= 2;
                else if (v == 7) curAttrs |= 4;
                else if (v == 22) curAttrs &= 0xFE;
                else if (v == 24) curAttrs &= 0xFD;
                else if (v == 27) curAttrs &= 0xFB;
                else if (v >= 30 && v <= 37) curFg = Ansi16[v - 30].ToArgb();
                else if (v == 39) curFg = -1;
                else if (v >= 40 && v <= 47) curBg = Ansi16[v - 40].ToArgb();
                else if (v == 49) curBg = -1;
                else if (v >= 90 && v <= 97) curFg = Ansi16[8 + (v - 90)].ToArgb();
                else if (v >= 100 && v <= 107) curBg = Ansi16[8 + (v - 100)].ToArgb();
                else if ((v == 38 || v == 48) && i + 1 < p.Length) {
                    int color = -1;
                    if (p[i + 1] == 5 && i + 2 < p.Length) { color = Color256(p[i + 2]).ToArgb(); i += 2; }
                    else if (p[i + 1] == 2 && i + 4 < p.Length) { color = Color.FromArgb(ClampByte(p[i + 2]), ClampByte(p[i + 3]), ClampByte(p[i + 4])).ToArgb(); i += 4; }
                    if (color != -1) { if (v == 38) curFg = color; else curBg = color; }
                }
            }
        }

        static int ClampByte(int x) { return x < 0 ? 0 : (x > 255 ? 255 : x); }

        static Color Color256(int n) {
            if (n < 0) n = 0; if (n > 255) n = 255;
            if (n < 16) return Ansi16[n];
            if (n < 232) {
                n -= 16;
                int r = (n / 36), g = (n / 6) % 6, b = n % 6;
                return Color.FromArgb(r == 0 ? 0 : 55 + r * 40, g == 0 ? 0 : 55 + g * 40, b == 0 ? 0 : 55 + b * 40);
            }
            int gray = 8 + (n - 232) * 10;
            return Color.FromArgb(gray, gray, gray);
        }
        #endregion

        #region Painting & Input
        Cell[] GetDisplayRow(int viewRow) {
            int firstScroll = Math.Max(0, scrollback.Count - scrollOffset);
            int idx = firstScroll + viewRow;
            if (idx < scrollback.Count) return scrollback[idx];
            int gr = idx - scrollback.Count;
            if (gr < 0 || gr >= rows) return null;
            var row = new Cell[cols];
            Array.Copy(cells, gr * cols, row, 0, cols);
            return row;
        }

        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(BackColor);
            int pad = 8;
            Color defFg = ForeColor, defBg = BackColor;
            Point s1 = selA, s2 = selB;
            bool hasSel = s1.X >= 0 && s2.X >= 0 && (s1 != s2);
            if (hasSel && (s1.Y > s2.Y || (s1.Y == s2.Y && s1.X > s2.X))) { var t = s1; s1 = s2; s2 = t; }

            lock (screenLock) {
                for (int r = 0; r < rows; r++) {
                    Cell[] row = GetDisplayRow(r);
                    if (row == null) continue;
                    int y = pad + r * cellH;
                    int c = 0;
                    while (c < cols) {
                        bool isSel = hasSel && ((r > s1.Y && r < s2.Y) || (r == s1.Y && r == s2.Y && c >= s1.X && c <= s2.X) || (r == s1.Y && r < s2.Y && c >= s1.X) || (r == s2.Y && r > s1.Y && c <= s2.X));
                        bool isCur = cursorVisible && scrollOffset == 0 && r == cy && c == cx && Focused;
                        var first = row[c];
                        int fgArgb = first.Fg, bgArgb = first.Bg;
                        byte attrs = first.Attrs;
                        int runEnd = c + 1;
                        if (!isCur && !isSel) {
                            while (runEnd < cols) {
                                bool nextSel = hasSel && ((r > s1.Y && r < s2.Y) || (r == s1.Y && r == s2.Y && runEnd >= s1.X && runEnd <= s2.X) || (r == s1.Y && r < s2.Y && runEnd >= s1.X) || (r == s2.Y && r > s1.Y && runEnd <= s2.X));
                                bool nextCur = cursorVisible && scrollOffset == 0 && r == cy && runEnd == cx && Focused;
                                if (nextSel || nextCur) break;
                                var nxt = row[runEnd];
                                if (nxt.Fg != fgArgb || nxt.Bg != bgArgb || nxt.Attrs != attrs) break;
                                runEnd++;
                            }
                        }
                        Color fg = fgArgb == -1 ? defFg : Color.FromArgb(fgArgb);
                        Color bg = bgArgb == -1 ? defBg : Color.FromArgb(bgArgb);
                        if ((attrs & 4) != 0) { var t = fg; fg = bg; bg = t; }
                        if (isSel) { bg = Color.FromArgb(56, 118, 138); fg = Color.White; }
                        if (isCur) { bg = dark ? Color.FromArgb(130, 210, 200) : Color.FromArgb(30, 85, 95); fg = bgArgb == -1 ? defBg : Color.FromArgb(bgArgb); }

                        int x = pad + c * cellW;
                        int runW = (runEnd - c) * cellW;
                        if (bg != defBg || isCur || isSel) {
                            using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, x, y, runW, cellH);
                        }
                        var text = new char[runEnd - c];
                        bool nonBlank = false;
                        for (int k = 0; k < text.Length; k++) {
                            char ch = row[c + k].Ch;
                            if (ch == '\0') ch = ' ';
                            if (ch != ' ') nonBlank = true;
                            text[k] = ch;
                        }
                        if (nonBlank) {
                            TextRenderer.DrawText(e.Graphics, new string(text), Font, new Point(x, y + 1), fg, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                        }
                        if ((attrs & 2) != 0) {
                            using (var pen = new Pen(fg)) e.Graphics.DrawLine(pen, x, y + cellH - 2, x + runW, y + cellH - 2);
                        }
                        c = runEnd;
                    }
                }
            }
        }

        protected override bool IsInputKey(Keys keyData) {
            switch (keyData & Keys.KeyCode) {
            case Keys.Up: case Keys.Down: case Keys.Left: case Keys.Right:
            case Keys.Tab: case Keys.Enter: case Keys.Escape:
            case Keys.Home: case Keys.End: case Keys.PageUp: case Keys.PageDown:
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e) {
            suppressNextChar = false;
            if (e.Control && e.Shift && e.KeyCode == Keys.C) { CopySelection(); e.Handled = true; suppressNextChar = true; return; }
            if ((e.Control && e.Shift && e.KeyCode == Keys.V) || (e.Shift && e.KeyCode == Keys.Insert) || (e.Control && e.KeyCode == Keys.V)) {
                PasteClipboard(); e.Handled = true; suppressNextChar = true; return;
            }
            if (e.Control && e.KeyCode == Keys.C && selA.X >= 0 && selA != selB) {
                CopySelection(); e.Handled = true; suppressNextChar = true; return;
            }

            string seq = null;
            string pre = appCursor ? "\x1bO" : "\x1b[";
            switch (e.KeyCode) {
            case Keys.Up: seq = pre + "A"; break;
            case Keys.Down: seq = pre + "B"; break;
            case Keys.Right: seq = pre + "C"; break;
            case Keys.Left: seq = pre + "D"; break;
            case Keys.Home: seq = pre + "H"; break;
            case Keys.End: seq = pre + "F"; break;
            case Keys.PageUp: seq = "\x1b[5~"; break;
            case Keys.PageDown: seq = "\x1b[6~"; break;
            case Keys.Insert: seq = "\x1b[2~"; break;
            case Keys.Delete: seq = "\x1b[3~"; break;
            case Keys.Back: seq = e.Alt ? "\x1b\x7f" : (e.Control ? "\b" : "\x7f"); break;
            case Keys.F1: seq = "\x1bOP"; break;
            case Keys.F2: seq = "\x1bOQ"; break;
            case Keys.F3: seq = "\x1bOR"; break;
            case Keys.F4: seq = "\x1bOS"; break;
            case Keys.F5: seq = "\x1b[15~"; break;
            case Keys.F6: seq = "\x1b[17~"; break;
            case Keys.F7: seq = "\x1b[18~"; break;
            case Keys.F8: seq = "\x1b[19~"; break;
            case Keys.F9: seq = "\x1b[20~"; break;
            case Keys.F10: seq = "\x1b[21~"; break;
            case Keys.F11: seq = "\x1b[23~"; break;
            case Keys.F12: seq = "\x1b[24~"; break;
            case Keys.Tab: if (e.Shift) seq = "\x1b[Z"; break;
            }
            if (seq != null) { SendText(seq); e.Handled = true; suppressNextChar = true; return; }
            base.OnKeyDown(e);
        }

        protected override void OnKeyPress(KeyPressEventArgs e) {
            if (suppressNextChar) { suppressNextChar = false; e.Handled = true; return; }
            SendText(e.KeyChar == '\n' ? "\r" : e.KeyChar.ToString());
            e.Handled = true;
        }

        Point HitCell(Point pt) {
            int pad = 8;
            int c = Math.Max(0, Math.Min(cols - 1, (pt.X - pad) / Math.Max(1, cellW)));
            int r = Math.Max(0, Math.Min(rows - 1, (pt.Y - pad) / Math.Max(1, cellH)));
            return new Point(c, r);
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            Focus();
            if (e.Button == MouseButtons.Left) {
                selecting = true;
                selA = selB = HitCell(e.Location);
                Invalidate();
            } else if (e.Button == MouseButtons.Right) {
                if (selA.X >= 0 && selA != selB) CopySelection(); else PasteClipboard();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            if (selecting) { selB = HitCell(e.Location); Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) {
            selecting = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e) {
            lock (screenLock) {
                if (!altScreen) {
                    int delta = (e.Delta / 120) * 3;
                    scrollOffset = Math.Max(0, Math.Min(scrollback.Count, scrollOffset + delta));
                    Invalidate();
                }
            }
            base.OnMouseWheel(e);
        }

        protected override void OnSizeChanged(EventArgs e) {
            base.OnSizeChanged(e);
            if (ClientSize.Width > 20 && ClientSize.Height > 20) UpdateGridSize();
        }
        #endregion

        public void StopProcess() {
            if (hProc != IntPtr.Zero) {
                if (WaitForSingleObject(hProc, 100) != 0) TerminateProcess(hProc, 0);
                CloseHandle(hProc); hProc = IntPtr.Zero;
            }
            if (hpcon != IntPtr.Zero) { ClosePseudoConsole(hpcon); hpcon = IntPtr.Zero; }
            if (ptyIn != null) { try { ptyIn.Dispose(); } catch {} ptyIn = null; }
            if (ptyOut != null) { try { ptyOut.Dispose(); } catch {} ptyOut = null; }
            if (hThread != IntPtr.Zero) { CloseHandle(hThread); hThread = IntPtr.Zero; }
        }

        protected override void Dispose(bool disposing) {
            disposed = true;
            repaintTimer.Dispose();
            StopProcess();
            base.Dispose(disposing);
        }
    }
}
