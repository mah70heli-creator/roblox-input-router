using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RobloxInputRouter
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct XINPUT_GAMEPAD
    {
        public ushort wButtons;
        public byte bLeftTrigger;
        public byte bRightTrigger;
        public short sThumbLX;
        public short sThumbLY;
        public short sThumbRX;
        public short sThumbRY;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct XINPUT_STATE { public uint dwPacketNumber; public XINPUT_GAMEPAD Gamepad; }

    public class MainForm : Form
    {
        private ListBox windowList;
        private ComboBox controllerBox;
        private ComboBox modeBox;
        private Button refreshBtn;
        private Button assignBtn;
        private Button startBtn;
        private Button stopBtn;
        private Label status;
        private RichTextBox log;

        private readonly List<IntPtr> robloxWindows = new List<IntPtr>();
        private readonly Dictionary<int, IntPtr> assignments = new Dictionary<int, IntPtr>();
        private System.Windows.Forms.Timer pollTimer;
        private readonly Dictionary<int, XINPUT_STATE> lastState = new Dictionary<int, XINPUT_STATE>();

        public MainForm()
        {
            Text = "Roblox Input Router - non-injecting (ProtoInput-style)";
            Width = 640; Height = 520;

            windowList = new ListBox { Left = 10, Top = 10, Width = 300, Height = 180 };
            controllerBox = new ComboBox { Left = 320, Top = 10, Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            for (int i = 0; i < 4; i++) controllerBox.Items.Add($"Controller {i}");
            controllerBox.SelectedIndex = 0;

            modeBox = new ComboBox { Left = 320, Top = 40, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            modeBox.Items.Add("PostMessage (no focus change)");
            modeBox.Items.Add("Foreground SendInput (brief focus)");
            modeBox.SelectedIndex = 0;

            refreshBtn = new Button { Text = "Refresh windows", Left = 320, Top = 75, Width = 150 };
            assignBtn = new Button { Text = "Assign controller->window", Left = 320, Top = 105, Width = 180 };
            startBtn = new Button { Text = "Start routing", Left = 320, Top = 140, Width = 120 };
            stopBtn = new Button { Text = "Stop", Left = 450, Top = 140, Width = 80 };

            status = new Label { Text = "Ready.", Left = 10, Top = 200, Width = 600 };
            log = new RichTextBox { Left = 10, Top = 225, Width = 600, Height = 250, ReadOnly = true };

            refreshBtn.Click += (s, e) => RefreshWindows();
            assignBtn.Click += (s, e) => Assign();
            startBtn.Click += (s, e) => Start();
            stopBtn.Click += (s, e) => Stop();

            Controls.AddRange(new Control[] { windowList, controllerBox, modeBox, refreshBtn, assignBtn, startBtn, stopBtn, status, log });

            RefreshWindows();
            Append("Hotkeys: F9 = stop routing. ESC = exit app.");
        }

        private void Append(string msg)
        {
            if (InvokeRequired) { Invoke(new Action(() => Append(msg))); return; }
            log.AppendText(msg + Environment.NewLine);
        }

        private void RefreshWindows()
        {
            windowList.Items.Clear();
            robloxWindows.Clear();
            foreach (var p in Process.GetProcessesByName("RobloxPlayerBeta"))
            {
                if (p.MainWindowHandle != IntPtr.Zero)
                {
                    robloxWindows.Add(p.MainWindowHandle);
                    windowList.Items.Add($"PID {p.Id}: {p.MainWindowTitle}");
                }
            }
            status.Text = $"Found {robloxWindows.Count} Roblox window(s).";
            Append($"Found {robloxWindows.Count} Roblox window(s).");
        }

        private void Assign()
        {
            if (windowList.SelectedIndex < 0) { status.Text = "Select a window first."; return; }
            int ci = controllerBox.SelectedIndex;
            IntPtr hwnd = robloxWindows[windowList.SelectedIndex];
            assignments[ci] = hwnd;
            Append($"Controller {ci} -> window index {windowList.SelectedIndex} (hwnd {hwnd}).");
            status.Text = $"Assigned controller {ci}.";
        }

        private void Start()
        {
            if (assignments.Count == 0) { status.Text = "No assignments. Assign first."; return; }
            pollTimer = new System.Windows.Forms.Timer { Interval = 8 };
            pollTimer.Tick += (s, e) => Tick();
            pollTimer.Start();
            Append("Routing started.");
            status.Text = "Routing...";
        }

        private void Stop()
        {
            if (pollTimer != null) pollTimer.Stop();
            Append("Routing stopped.");
            status.Text = "Stopped.";
        }

        private void Tick()
        {
            if ((GetAsyncKeyState((int)Keys.F9) & 0x8000) != 0) { Stop(); return; }
            if ((GetAsyncKeyState((int)Keys.Escape) & 0x8000) != 0) { Application.Exit(); return; }

            bool foregroundMode = modeBox.SelectedIndex == 1;

            foreach (var kv in new Dictionary<int, IntPtr>(assignments))
            {
                int ci = kv.Key;
                IntPtr hwnd = kv.Value;
                XINPUT_STATE st;
                if (XInputGetState(ci, out st) != 0) continue;

                if (!lastState.ContainsKey(ci)) lastState[ci] = st;
                var prev = lastState[ci];

                ushort changed = (ushort)(st.Gamepad.wButtons ^ prev.Gamepad.wButtons);
                ushort pressed = (ushort)(changed & st.Gamepad.wButtons);
                ushort released = (ushort)(changed & prev.Gamepad.wButtons);

                RouteButton(hwnd, pressed, released, XINPUT_GAMEPAD_A, VK_SPACE, foregroundMode);
                RouteButton(hwnd, pressed, released, XINPUT_GAMEPAD_B, VK_ESCAPE, foregroundMode);
                RouteButton(hwnd, pressed, released, XINPUT_GAMEPAD_X, (int)Keys.R, foregroundMode);
                RouteButton(hwnd, pressed, released, XINPUT_GAMEPAD_Y, (int)Keys.F, foregroundMode);
                RouteButton(hwnd, pressed, released, XINPUT_GAMEPAD_LEFT_SHOULDER, (int)Keys.Q, foregroundMode);
                RouteButton(hwnd, pressed, released, XINPUT_GAMEPAD_RIGHT_SHOULDER, (int)Keys.E, foregroundMode);
                RouteButton(hwnd, pressed, released, XINPUT_GAMEPAD_DPAD_UP, (int)Keys.Up, foregroundMode);
                RouteButton(hwnd, pressed, released, XINPUT_GAMEPAD_DPAD_DOWN, (int)Keys.Down, foregroundMode);
                RouteButton(hwnd, pressed, released, XINPUT_GAMEPAD_DPAD_LEFT, (int)Keys.Left, foregroundMode);
                RouteButton(hwnd, pressed, released, XINPUT_GAMEPAD_DPAD_RIGHT, (int)Keys.Right, foregroundMode);

                lastState[ci] = st;
            }
        }

        private void RouteButton(IntPtr hwnd, ushort pressed, ushort released, ushort btn, int vk, bool foregroundMode)
        {
            if ((pressed & btn) != 0) SendKey(hwnd, vk, true, foregroundMode);
            if ((released & btn) != 0) SendKey(hwnd, vk, false, foregroundMode);
        }

        private void SendKey(IntPtr hwnd, int vk, bool down, bool foregroundMode)
        {
            if (foregroundMode)
            {
                IntPtr prev = GetForegroundWindow();
                if (prev != hwnd)
                {
                    AttachThreadInput(GetWindowThreadProcessId(prev, out _), GetWindowThreadProcessId(hwnd, out _), true);
                    SetForegroundWindow(hwnd);
                }
                INPUT input = new INPUT();
                input.type = 1;
                input.ki.wVk = (ushort)vk;
                input.ki.dwFlags = down ? 0u : 2u;
                SendInput(1, new INPUT[] { input }, Marshal.SizeOf(typeof(INPUT)));
                if (prev != hwnd && prev != IntPtr.Zero)
                {
                    SetForegroundWindow(prev);
                    AttachThreadInput(GetWindowThreadProcessId(prev, out _), GetWindowThreadProcessId(hwnd, out _), false);
                }
            }
            else
            {
                uint msg = down ? WM_KEYDOWN : WM_KEYUP;
                PostMessage(hwnd, msg, (IntPtr)vk, IntPtr.Zero);
            }
        }

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("user32.dll")] static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("xinput1_4.dll")] static extern int XInputGetState(int dwUserIndex, out XINPUT_STATE pState);

        const uint WM_KEYDOWN = 0x0100;
        const uint WM_KEYUP = 0x0101;
        const int VK_SPACE = 0x20;
        const int VK_ESCAPE = 0x1B;

        const ushort XINPUT_GAMEPAD_A = 0x1000;
        const ushort XINPUT_GAMEPAD_B = 0x2000;
        const ushort XINPUT_GAMEPAD_X = 0x4000;
        const ushort XINPUT_GAMEPAD_Y = 0x8000;
        const ushort XINPUT_GAMEPAD_LEFT_SHOULDER = 0x0100;
        const ushort XINPUT_GAMEPAD_RIGHT_SHOULDER = 0x0200;
        const ushort XINPUT_GAMEPAD_DPAD_UP = 0x0001;
        const ushort XINPUT_GAMEPAD_DPAD_DOWN = 0x0002;
        const ushort XINPUT_GAMEPAD_DPAD_LEFT = 0x0004;
        const ushort XINPUT_GAMEPAD_DPAD_RIGHT = 0x0008;

        [StructLayout(LayoutKind.Sequential)]
        struct INPUT { public uint type; public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)]
        struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }
    }
}