using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KeepOnline
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public sealed class RoundedButton : Button
    {
        private bool _isHovered;
        private bool _isPressed;

        public Color NormalBackColor { get; set; }
        public Color HoverBackColor { get; set; }
        public Color PressedBackColor { get; set; }
        public Color DisabledBackColor { get; set; }
        public Color DisabledForeColor { get; set; }
        public int CornerRadius { get; set; }

        public RoundedButton()
        {
            CornerRadius = 10;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            _isPressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                _isPressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _isPressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color bg = !Enabled
                ? DisabledBackColor
                : (_isPressed ? PressedBackColor : (_isHovered ? HoverBackColor : NormalBackColor));
            Color fg = Enabled ? ForeColor : DisabledForeColor;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = CreateRoundedPath(rect, CornerRadius))
            using (SolidBrush brush = new SolidBrush(bg))
            {
                g.FillPath(brush, path);
            }

            if (Focused && Enabled)
            {
                Rectangle focusRect = new Rectangle(2, 2, Width - 5, Height - 5);
                using (GraphicsPath focusPath = CreateRoundedPath(focusRect, Math.Max(4, CornerRadius - 2)))
                using (Pen focusPen = new Pen(Color.FromArgb(180, Color.White), 1.5f))
                {
                    g.DrawPath(focusPen, focusPath);
                }
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                ClientRectangle,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        internal static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public sealed class MainForm : Form
    {
        // --- Win32 Constants ---
        private const int WH_MOUSE_LL = 14;
        private const int WM_MOUSEMOVE = 0x0200;
        private const uint LLMHF_INJECTED = 0x00000001;
        private const uint LLMHF_LOWER_IL_INJECTED = 0x00000002;

        private const uint INPUT_MOUSE = 0;
        private const uint MOUSEEVENTF_MOVE = 0x0001;

        private const uint ES_CONTINUOUS = 0x80000000;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001;
        private const uint ES_DISPLAY_REQUIRED = 0x00000002;

        private static readonly IntPtr INJECTED_TAG = new IntPtr(0x4B454550); // "KEEP"

        // --- Semantic Design Tokens ---
        private static readonly Color WindowBg = Color.FromArgb(241, 245, 249);      // #F1F5F9
        private static readonly Color CardBg = Color.White;                          // #FFFFFF
        private static readonly Color CardBorder = Color.FromArgb(226, 232, 240);    // #E2E8F0
        private static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);      // #0F172A
        private static readonly Color TextSecondary = Color.FromArgb(71, 85, 105);   // #475569
        private static readonly Color TextMuted = Color.FromArgb(100, 116, 139);     // #64748B
        private static readonly Color OnlineGreen = Color.FromArgb(22, 163, 74);     // #16A34A
        private static readonly Color OnlinePillBg = Color.FromArgb(220, 252, 231);  // #DCFCE7
        private static readonly Color OnlinePillFg = Color.FromArgb(22, 101, 52);    // #166534
        private static readonly Color IdlePillBg = Color.FromArgb(241, 245, 249);    // #F1F5F9
        private static readonly Color IdleDot = Color.FromArgb(148, 163, 184);       // #94A3B8

        // --- App State ---
        private readonly Timer _moveTimer;
        private readonly Timer _armTimer;
        private readonly Timer _pulseTimer;
        private bool _isRunning;
        private bool _hookArmed;
        private int _moveDirection = 1;
        private double _pulsePhase;
        private string _statusTitle = "Stopped";
        private string _statusDetail = "Click Start to begin mini mouse movements.";
        private POINT _lastKnownPos;
        private IntPtr _mouseHook = IntPtr.Zero;
        private LowLevelMouseProc _hookCallback;

        // --- UI Controls ---
        private readonly RoundedButton _startButton;
        private readonly RoundedButton _stopButton;

        public MainForm()
        {
            Text = "Keep Teams Online";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(396, 254);
            BackColor = WindowBg;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            DoubleBuffered = true;

            _startButton = new RoundedButton
            {
                Text = "Start",
                Location = new Point(36, 152),
                Size = new Size(154, 44),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.White,
                NormalBackColor = Color.FromArgb(37, 99, 235),
                HoverBackColor = Color.FromArgb(29, 78, 216),
                PressedBackColor = Color.FromArgb(30, 64, 175),
                DisabledBackColor = Color.FromArgb(226, 232, 240),
                DisabledForeColor = Color.FromArgb(100, 116, 139),
                Cursor = Cursors.Hand,
                TabIndex = 0
            };
            _startButton.Click += (s, e) => StartKeepingOnline();

            _stopButton = new RoundedButton
            {
                Text = "Stop",
                Location = new Point(206, 152),
                Size = new Size(154, 44),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.White,
                NormalBackColor = Color.FromArgb(220, 38, 38),
                HoverBackColor = Color.FromArgb(185, 28, 28),
                PressedBackColor = Color.FromArgb(153, 27, 27),
                DisabledBackColor = Color.FromArgb(241, 245, 249),
                DisabledForeColor = Color.FromArgb(148, 163, 184),
                Enabled = false,
                Cursor = Cursors.Hand,
                TabIndex = 1
            };
            _stopButton.Click += (s, e) => StopKeepingOnline("Stopped by user.");

            Controls.Add(_startButton);
            Controls.Add(_stopButton);

            AcceptButton = _startButton;
            CancelButton = _stopButton;

            _moveTimer = new Timer { Interval = 15000 };
            _moveTimer.Tick += OnMoveTimerTick;

            _armTimer = new Timer { Interval = 800 };
            _armTimer.Tick += OnArmTimerTick;

            _pulseTimer = new Timer { Interval = 50 };
            _pulseTimer.Tick += OnPulseTimerTick;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // Main elevated card
            Rectangle cardRect = new Rectangle(16, 16, ClientSize.Width - 32, ClientSize.Height - 32);
            using (GraphicsPath cardPath = RoundedButton.CreateRoundedPath(cardRect, 14))
            using (SolidBrush cardBrush = new SolidBrush(CardBg))
            using (Pen borderPen = new Pen(CardBorder, 1f))
            {
                g.FillPath(cardBrush, cardPath);
                g.DrawPath(borderPen, cardPath);
            }

            // Header vector icon (activity pulse badge)
            Rectangle iconBox = new Rectangle(36, 36, 32, 32);
            Color iconBg = _isRunning ? OnlinePillBg : IdlePillBg;
            Color iconFg = _isRunning ? OnlineGreen : TextSecondary;
            using (GraphicsPath iconPath = RoundedButton.CreateRoundedPath(iconBox, 8))
            using (SolidBrush iconBrush = new SolidBrush(iconBg))
            {
                g.FillPath(iconBrush, iconPath);
            }
            using (Pen pulsePen = new Pen(iconFg, 2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLines(pulsePen, new[]
                {
                    new Point(42, 52),
                    new Point(47, 52),
                    new Point(50, 44),
                    new Point(54, 60),
                    new Point(57, 52),
                    new Point(62, 52)
                });
            }

            // Status pill on top-right
            string pillText = _isRunning ? "ONLINE" : "IDLE";
            Rectangle pillRect = new Rectangle(ClientSize.Width - 114, 39, 78, 26);
            using (GraphicsPath pillPath = RoundedButton.CreateRoundedPath(pillRect, 13))
            using (SolidBrush pillBrush = new SolidBrush(_isRunning ? OnlinePillBg : IdlePillBg))
            {
                g.FillPath(pillBrush, pillPath);
            }

            // Animated status dot inside pill
            int dotX = pillRect.X + 12;
            int dotY = pillRect.Y + 9;
            if (_isRunning)
            {
                double wave = (Math.Sin(_pulsePhase) + 1.0) * 0.5; // 0..1
                int haloAlpha = (int)(110 * (1.0 - wave));
                int haloExpand = (int)(4 * wave);
                using (SolidBrush haloBrush = new SolidBrush(Color.FromArgb(haloAlpha, OnlineGreen)))
                {
                    g.FillEllipse(haloBrush, dotX - haloExpand, dotY - haloExpand, 8 + haloExpand * 2, 8 + haloExpand * 2);
                }
            }
            using (SolidBrush dotBrush = new SolidBrush(_isRunning ? OnlineGreen : IdleDot))
            {
                g.FillEllipse(dotBrush, dotX, dotY, 8, 8);
            }

            using (Font pillFont = new Font("Segoe UI", 8F, FontStyle.Bold))
            {
                Rectangle pillTextRect = new Rectangle(pillRect.X + 22, pillRect.Y, pillRect.Width - 26, pillRect.Height);
                TextRenderer.DrawText(
                    g,
                    pillText,
                    pillFont,
                    pillTextRect,
                    _isRunning ? OnlinePillFg : TextSecondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            // Main status title
            using (Font titleFont = new Font("Segoe UI", 13.5F, FontStyle.Bold))
            {
                Rectangle titleRect = new Rectangle(80, 34, 194, 34);
                TextRenderer.DrawText(
                    g,
                    _statusTitle,
                    titleFont,
                    titleRect,
                    TextPrimary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            // Helper / status detail text
            using (Font detailFont = new Font("Segoe UI", 9.25F, FontStyle.Regular))
            {
                Rectangle detailRect = new Rectangle(36, 82, ClientSize.Width - 72, 48);
                TextRenderer.DrawText(
                    g,
                    _statusDetail,
                    detailFont,
                    detailRect,
                    TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.WordBreak);
            }

            // Subtle divider + footer spec line
            using (Pen divPen = new Pen(CardBorder, 1f))
            {
                g.DrawLine(divPen, 36, 208, ClientSize.Width - 36, 208);
            }
            using (Font footerFont = new Font("Segoe UI", 8.25F, FontStyle.Regular))
            {
                Rectangle footerRect = new Rectangle(36, 212, ClientSize.Width - 72, 20);
                TextRenderer.DrawText(
                    g,
                    "2px micro-move  \u2022  every 15s  \u2022  auto-stops on mouse move",
                    footerFont,
                    footerRect,
                    TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        private void OnPulseTimerTick(object sender, EventArgs e)
        {
            _pulsePhase += 0.18;
            if (_pulsePhase > Math.PI * 2) _pulsePhase -= Math.PI * 2;
            Invalidate(new Rectangle(ClientSize.Width - 118, 35, 86, 34));
        }

        private void StartKeepingOnline()
        {
            if (_isRunning) return;

            _isRunning = true;
            _hookArmed = false;
            _pulsePhase = 0;

            _startButton.Enabled = false;
            _stopButton.Enabled = true;

            _statusTitle = "Keeping teams online";
            _statusDetail = "Mini mouse movements are active. Move your mouse to stop automatically.";

            SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED);

            InstallMouseHook();
            _armTimer.Start();
            _moveTimer.Start();
            _pulseTimer.Start();
            Invalidate();
        }

        private void StopKeepingOnline(string reason)
        {
            if (!_isRunning) return;

            _isRunning = false;
            _hookArmed = false;

            _armTimer.Stop();
            _moveTimer.Stop();
            _pulseTimer.Stop();
            UninstallMouseHook();

            SetThreadExecutionState(ES_CONTINUOUS);

            _startButton.Enabled = true;
            _stopButton.Enabled = false;

            _statusTitle = "Stopped";
            _statusDetail = reason;
            Invalidate();
        }

        private void OnArmTimerTick(object sender, EventArgs e)
        {
            _armTimer.Stop();
            if (!_isRunning) return;

            GetCursorPos(out _lastKnownPos);
            _hookArmed = true;

            PerformMiniMouseMove();
        }

        private void OnMoveTimerTick(object sender, EventArgs e)
        {
            if (!_isRunning) return;
            PerformMiniMouseMove();
        }

        private void PerformMiniMouseMove()
        {
            int delta = 2 * _moveDirection;
            _moveDirection *= -1;

            var input = new INPUT
            {
                type = INPUT_MOUSE,
                U = new InputUnion
                {
                    mi = new MOUSEINPUT
                    {
                        dx = delta,
                        dy = delta,
                        mouseData = 0,
                        dwFlags = MOUSEEVENTF_MOVE,
                        time = 0,
                        dwExtraInfo = INJECTED_TAG
                    }
                }
            };

            SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT)));
            GetCursorPos(out _lastKnownPos);
        }

        private void InstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero) return;

            _hookCallback = MouseHookProc;
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr moduleHandle = GetModuleHandle(curModule.ModuleName);
                _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _hookCallback, moduleHandle, 0);
            }
        }

        private void UninstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }

        private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _isRunning && _hookArmed && wParam == (IntPtr)WM_MOUSEMOVE)
            {
                var hookStruct = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));

                bool isInjected = (hookStruct.flags & (LLMHF_INJECTED | LLMHF_LOWER_IL_INJECTED)) != 0
                                  || hookStruct.dwExtraInfo == INJECTED_TAG;

                if (!isInjected)
                {
                    int dx = Math.Abs(hookStruct.pt.X - _lastKnownPos.X);
                    int dy = Math.Abs(hookStruct.pt.Y - _lastKnownPos.Y);

                    if (dx >= 3 || dy >= 3)
                    {
                        BeginInvoke((Action)(() => StopKeepingOnline("Stopped: real mouse movement detected.")));
                    }
                }
            }

            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            StopKeepingOnline("Closed.");
            base.OnFormClosing(e);
        }

        // --- Win32 P/Invoke ---
        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)]
            public MOUSEINPUT mi;
            [FieldOffset(0)]
            public KEYBDINPUT ki;
            [FieldOffset(0)]
            public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint esFlags);
    }
}
