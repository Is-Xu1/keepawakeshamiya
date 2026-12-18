using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KeepOnline
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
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

        // --- App State ---
        private readonly Timer _moveTimer;
        private readonly Timer _armTimer;
        private bool _isRunning;
        private bool _hookArmed;
        private int _moveDirection = 1;
        private POINT _lastKnownPos;
        private IntPtr _mouseHook = IntPtr.Zero;
        private LowLevelMouseProc _hookCallback; // Keep delegate alive to prevent GC

        // --- UI Controls ---
        private readonly Label _statusBadge;
        private readonly Label _statusLabel;
        private readonly Label _detailLabel;
        private readonly Button _startButton;
        private readonly Button _stopButton;

        public MainForm()
        {
            Text = "Keep Teams Online";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(340, 200);
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);

            _statusBadge = new Label
            {
                AutoSize = false,
                Size = new Size(12, 12),
                Location = new Point(24, 28),
                BackColor = Color.FromArgb(148, 163, 184)
            };
            MakeCircular(_statusBadge);

            _statusLabel = new Label
            {
                Text = "Stopped",
                Location = new Point(44, 22),
                Size = new Size(272, 24),
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            _detailLabel = new Label
            {
                Text = "Click Start to begin mini mouse movements.",
                Location = new Point(24, 54),
                Size = new Size(292, 42),
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            _startButton = new Button
            {
                Text = "Start",
                Location = new Point(24, 118),
                Size = new Size(138, 44),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _startButton.FlatAppearance.BorderSize = 0;
            _startButton.Click += (s, e) => StartKeepingOnline();

            _stopButton = new Button
            {
                Text = "Stop",
                Location = new Point(178, 118),
                Size = new Size(138, 44),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            _stopButton.FlatAppearance.BorderSize = 0;
            _stopButton.Click += (s, e) => StopKeepingOnline("Stopped by user.");

            Controls.Add(_statusBadge);
            Controls.Add(_statusLabel);
            Controls.Add(_detailLabel);
            Controls.Add(_startButton);
            Controls.Add(_stopButton);

            _moveTimer = new Timer
            {
                Interval = 15000 // Mini movement every 15 seconds
            };
            _moveTimer.Tick += OnMoveTimerTick;

            _armTimer = new Timer
            {
                Interval = 800 // Brief grace period after clicking Start
            };
            _armTimer.Tick += OnArmTimerTick;
        }

        private static void MakeCircular(Control control)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(0, 0, control.Width, control.Height);
                control.Region = new Region(path);
            }
        }

        private void StartKeepingOnline()
        {
            if (_isRunning) return;

            _isRunning = true;
            _hookArmed = false;

            _startButton.Enabled = false;
            _startButton.BackColor = Color.FromArgb(147, 197, 253);

            _stopButton.Enabled = true;
            _stopButton.BackColor = Color.FromArgb(220, 38, 38);
            _stopButton.ForeColor = Color.White;

            _statusBadge.BackColor = Color.FromArgb(34, 197, 94); // Online green
            _statusLabel.Text = "Keeping teams online";
            _detailLabel.Text = "Mini mouse movements active. Move your mouse to stop.";

            SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED);

            InstallMouseHook();
            _armTimer.Start();
            _moveTimer.Start();
        }

        private void StopKeepingOnline(string reason)
        {
            if (!_isRunning) return;

            _isRunning = false;
            _hookArmed = false;

            _armTimer.Stop();
            _moveTimer.Stop();
            UninstallMouseHook();

            SetThreadExecutionState(ES_CONTINUOUS);

            _startButton.Enabled = true;
            _startButton.BackColor = Color.FromArgb(37, 99, 235);

            _stopButton.Enabled = false;
            _stopButton.BackColor = Color.FromArgb(226, 232, 240);
            _stopButton.ForeColor = Color.FromArgb(71, 85, 105);

            _statusBadge.BackColor = Color.FromArgb(148, 163, 184);
            _statusLabel.Text = "Stopped";
            _detailLabel.Text = reason;
        }

        private void OnArmTimerTick(object sender, EventArgs e)
        {
            _armTimer.Stop();
            if (!_isRunning) return;

            GetCursorPos(out _lastKnownPos);
            _hookArmed = true;

            // Perform an initial mini movement right after arming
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
