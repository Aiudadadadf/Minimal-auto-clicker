using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Use alias to avoid 'Timer' ambiguity
using WinFormsTimer = System.Windows.Forms.Timer;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // If you're on .NET Framework, replace these two lines with:
        // Application.EnableVisualStyles();
        // Application.SetCompatibleTextRenderingDefault(false);
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

public class MainForm : Form
{
    private readonly NumericUpDown intervalMs;
    private readonly ComboBox buttonSelect;
    private readonly Button startBtn;
    private readonly Button stopBtn;
    private readonly Label statusLabel;
    private readonly Label hotkeyLabel;
    private readonly WinFormsTimer clickTimer;

    // ===== Global Hotkey Settings =====
    private const int HOTKEY_ID = 1;          // any unique id per window
    private const uint MOD_NONE = 0x0000;     // add MOD_CONTROL (0x2), MOD_ALT (0x1), etc. if desired
    private const Keys HOTKEY_KEY = Keys.F6;  // change to your preferred key (e.g., Keys.F8)

    public MainForm()
    {
        Text = "Simple Autoclicker";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(360, 180);

        var intervalLabel = new Label { Text = "Interval (ms):", AutoSize = true, Location = new Point(16, 18) };
        intervalMs = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 100000,
            Value = 100,
            Increment = 10,
            Location = new Point(110, 15),
            Width = 80
        };

        var buttonLabel = new Label { Text = "Button:", AutoSize = true, Location = new Point(16, 55) };
        buttonSelect = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(110, 52),
            Width = 120
        };
        buttonSelect.Items.AddRange(new object[] { "Left", "Right", "Middle" });
        buttonSelect.SelectedIndex = 0;

        startBtn = new Button { Text = "Start", Location = new Point(16, 95), Width = 90 };
        stopBtn = new Button { Text = "Stop", Location = new Point(116, 95), Width = 90, Enabled = false };
        statusLabel = new Label { Text = "Idle", AutoSize = true, Location = new Point(220, 100) };

        hotkeyLabel = new Label
        {
            Text = $"Hotkey: {HOTKEY_KEY} to Toggle",
            AutoSize = true,
            Location = new Point(16, 135),
            ForeColor = SystemColors.GrayText
        };

        Controls.Add(intervalLabel);
        Controls.Add(intervalMs);
        Controls.Add(buttonLabel);
        Controls.Add(buttonSelect);
        Controls.Add(startBtn);
        Controls.Add(stopBtn);
        Controls.Add(statusLabel);
        Controls.Add(hotkeyLabel);

        clickTimer = new WinFormsTimer();
        clickTimer.Tick += (s, e) => DoClick();
        startBtn.Click += (s, e) => StartClicking();
        stopBtn.Click += (s, e) => StopClicking();

        // Optional: ESC key stops clicking for safety
        KeyPreview = true;
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape) StopClicking();
        };
    }

    // Register hotkey when the window handle is ready
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RegisterGlobalHotkey();
    }

    // Unregister hotkey when closing
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        UnregisterGlobalHotkey();
        base.OnFormClosed(e);
    }

    private void RegisterGlobalHotkey()
    {
        // Convert Keys to virtual-key code
        uint vk = (uint)HOTKEY_KEY;
        bool ok = RegisterHotKey(this.Handle, HOTKEY_ID, MOD_NONE, vk);
        if (!ok)
        {
            // If registration failed, let the user know (maybe the key is already in use)
            MessageBox.Show(
                $"Failed to register global hotkey {HOTKEY_KEY}. " +
                "Try running as Administrator or change the key.",
                "Hotkey",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
            hotkeyLabel.Text = $"Hotkey: (failed) {HOTKEY_KEY}";
            hotkeyLabel.ForeColor = Color.Firebrick;
        }
    }

    private void UnregisterGlobalHotkey()
    {
        try { UnregisterHotKey(this.Handle, HOTKEY_ID); } catch { /* ignore */ }
    }

    // Catch WM_HOTKEY to toggle start/stop
    protected override void WndProc(ref Message m)
    {
        const int WM_HOTKEY = 0x0312;
        if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
        {
            ToggleClicking();
            return;
        }
        base.WndProc(ref m);
    }

    private void ToggleClicking()
    {
        if (clickTimer.Enabled) StopClicking();
        else StartClicking();
    }

    private void StartClicking()
    {
        clickTimer.Interval = (int)intervalMs.Value;
        clickTimer.Start();
        startBtn.Enabled = false;
        stopBtn.Enabled = true;
        intervalMs.Enabled = false;
        buttonSelect.Enabled = false;
        statusLabel.Text = $"Clicking… (Esc to stop, {HOTKEY_KEY} to toggle)";
    }

    private void StopClicking()
    {
        clickTimer.Stop();
        startBtn.Enabled = true;
        stopBtn.Enabled = false;
        intervalMs.Enabled = true;
        buttonSelect.Enabled = true;
        statusLabel.Text = "Idle";
    }

    private void DoClick()
    {
        var (down, up) = GetMouseFlags(buttonSelect.SelectedItem?.ToString() ?? "Left");

        INPUT[] inputs = new INPUT[2];

        inputs[0].type = INPUT_MOUSE;
        inputs[0].mi = new MOUSEINPUT
        {
            dx = 0,
            dy = 0,
            mouseData = 0,
            dwFlags = down,
            time = 0,
            dwExtraInfo = UIntPtr.Zero
        };

        inputs[1].type = INPUT_MOUSE;
        inputs[1].mi = new MOUSEINPUT
        {
            dx = 0,
            dy = 0,
            mouseData = 0,
            dwFlags = up,
            time = 0,
            dwExtraInfo = UIntPtr.Zero
        };

        uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        if (sent != inputs.Length)
        {
            StopClicking();
            MessageBox.Show("SendInput failed; stopped clicking.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static (uint down, uint up) GetMouseFlags(string which)
    {
        return which switch
        {
            "Right" => (MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP),
            "Middle" => (MOUSEEVENTF_MIDDLEDOWN, MOUSEEVENTF_MIDDLEUP),
            _ => (MOUSEEVENTF_LEFTDOWN, MOUSEEVENTF_LEFTUP),
        };
    }

    // ========== Win32 Interop ==========
    private const int INPUT_MOUSE = 0;

    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public int type;
        public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
