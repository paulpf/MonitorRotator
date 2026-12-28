using System.Runtime.InteropServices;
using System.Text.Json;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MonitorRotator;

internal static class Program
{
    [STAThread]
    static void Main() { ApplicationConfiguration.Initialize(); Application.Run(new MainForm()); }
}

internal sealed class DisplayItem
{
    public string Device { get; init; } = "";
    public string Label { get; init; } = "";
    public Rectangle Bounds { get; init; }
    public override string ToString() => Label;
}

internal sealed class Settings
{
    public string Device { get; set; } = "";
}

internal sealed class MainForm : Form
{
    const int WM_HOTKEY = 0x0312;
    const uint MOD_CONTROL = 0x0002, MOD_ALT = 0x0001, MOD_NOREPEAT = 0x4000;
    const int HOT_PORTRAIT = 101, HOT_LANDSCAPE = 102;
    const int ENUM_CURRENT_SETTINGS = -1;
    const int DISP_CHANGE_SUCCESSFUL = 0;
    const uint CDS_TEST = 0x00000002, CDS_UPDATEREGISTRY = 0x00000001;
    const uint DM_POSITION = 0x00000020, DM_DISPLAYORIENTATION = 0x00000080;
    const uint DM_PELSWIDTH = 0x00080000, DM_PELSHEIGHT = 0x00100000;
    const uint DMDO_DEFAULT = 0, DMDO_90 = 1;
    const string AppName = "MonitorRotator";

    readonly ComboBox monitors = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 370 };
    readonly Button refreshButton = new() { Text = "Aktualisieren", AutoSize = true };
    readonly Button identifyButton = new() { Text = "Identifizieren", AutoSize = true };
    readonly Button portraitButton = new() { Text = "Hochformat (Strg+Alt+H)", AutoSize = true };
    readonly Button landscapeButton = new() { Text = "Querformat (Strg+Alt+Q)", AutoSize = true };
    readonly Label status = new() { AutoSize = true, MaximumSize = new Size(450, 0), Text = "Monitor auswählen." };
    readonly NotifyIcon tray;
    readonly CheckBox autoStart = new() { Text = "Mit Windows starten (im Infobereich)", AutoSize = true };
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    bool exiting;
    readonly string settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorRotator", "settings.json");

    public MainForm()
    {
        Text = AppName;
        ClientSize = new Size(490, 240);
        MinimumSize = new Size(510, 290);
        Controls.Add(CreateMainLayout());
        tray = CreateTrayIcon();
        WireUiEvents();
        WireFormEvents();
    }

    FlowLayoutPanel CreateMainLayout()
    {
        var layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true
        };
        layout.Controls.Add(new Label { Text = "Zielmonitor:", AutoSize = true });
        layout.Controls.Add(monitors);

        var monitorActions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        monitorActions.Controls.Add(refreshButton);
        monitorActions.Controls.Add(identifyButton);
        layout.Controls.Add(monitorActions);

        var rotationActions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        rotationActions.Controls.Add(portraitButton);
        rotationActions.Controls.Add(landscapeButton);
        layout.Controls.Add(rotationActions);
        layout.Controls.Add(autoStart);
        layout.Controls.Add(status);
        return layout;
    }

    NotifyIcon CreateTrayIcon()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Öffnen", null, (_, _) => ShowWindow());
        menu.Items.Add("Hochformat", null, (_, _) => Rotate(true));
        menu.Items.Add("Querformat", null, (_, _) => Rotate(false));
        menu.Items.Add("Beenden", null, (_, _) => { exiting = true; Close(); });

        return new NotifyIcon
        {
            Icon = new Icon(Path.Combine(AppContext.BaseDirectory, $"{AppName}.ico")),
            Text = AppName,
            ContextMenuStrip = menu,
            Visible = true
        };
    }

    void WireUiEvents()
    {
        autoStart.CheckedChanged += (_, _) => SetAutoStart(autoStart.Checked);
        monitors.SelectedIndexChanged += (_, _) => Save();
        refreshButton.Click += (_, _) => RefreshMonitors();
        identifyButton.Click += (_, _) => Identify();
        portraitButton.Click += (_, _) => Rotate(true);
        landscapeButton.Click += (_, _) => Rotate(false);
        tray.DoubleClick += (_, _) => ShowWindow();
    }

    void WireFormEvents()
    {
        Load += (_, _) => { RefreshMonitors(); RegisterKeys(); autoStart.Checked = IsAutoStartEnabled(); };
        Shown += (_, _) =>
        {
            if (Environment.GetCommandLineArgs().Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase)))
                BeginInvoke(new Action(Hide));
        };
        FormClosing += (_, e) =>
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        };
        FormClosed += (_, _) =>
        {
            UnregisterHotKey(Handle, HOT_PORTRAIT);
            UnregisterHotKey(Handle, HOT_LANDSCAPE);
            tray.Dispose();
        };
    }

    void ShowWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    bool IsAutoStartEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(AppName) is string value && value.Contains(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
    }
    void SetAutoStart(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled) key.SetValue(AppName, $"\"{Application.ExecutablePath}\" --tray");
            else key.DeleteValue(AppName, false);
            status.Text = enabled ? "Autostart aktiviert. Die App startet beim nächsten Anmelden im Infobereich." : "Autostart deaktiviert.";
        }
        catch (Exception ex)
        {
            status.Text = "Autostart konnte nicht geändert werden: " + ex.Message;
        }
    }
    void RegisterKeys()
    {
        bool a = RegisterHotKey(Handle, HOT_PORTRAIT, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.H);
        bool b = RegisterHotKey(Handle, HOT_LANDSCAPE, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.Q);
        if (!a || !b) status.Text = "Mindestens ein Hotkey ist bereits belegt. Buttons funktionieren weiterhin.";
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY) { int id = m.WParam.ToInt32(); if (id == HOT_PORTRAIT) Rotate(true); if (id == HOT_LANDSCAPE) Rotate(false); }
        base.WndProc(ref m);
    }
    void RefreshMonitors()
    {
        string saved = (monitors.SelectedItem as DisplayItem)?.Device ?? LoadDevice();
        monitors.Items.Clear();
        foreach (var screen in Screen.AllScreens)
        {
            monitors.Items.Add(new DisplayItem { Device = screen.DeviceName, Bounds = screen.Bounds,
                Label = $"{screen.DeviceName}  ({screen.Bounds.Width} x {screen.Bounds.Height}){(screen.Primary ? "  [Primär]" : "")}" });
        }
        for (int i = 0; i < monitors.Items.Count; i++)
            if (((DisplayItem)monitors.Items[i]!).Device == saved) { monitors.SelectedIndex = i; break; }
        if (monitors.SelectedIndex < 0) status.Text = "Bitte Zielmonitor auswählen. Gespeicherter Monitor eventuell nicht verbunden.";
    }
    string LoadDevice()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(settingsPath))?.Device ?? ""; }
        catch { return ""; }
    }
    void Save()
    {
        if (monitors.SelectedItem is not DisplayItem item) return;
        try { Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!); File.WriteAllText(settingsPath, JsonSerializer.Serialize(new Settings { Device = item.Device })); status.Text = $"Ausgewählt: {item.Device}"; }
        catch (Exception ex) { status.Text = "Speichern fehlgeschlagen: " + ex.Message; }
    }
    void Identify()
    {
        foreach (var screen in Screen.AllScreens)
        {
            var label = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual,
                Bounds = new Rectangle(screen.Bounds.X + screen.Bounds.Width / 2 - 150, screen.Bounds.Y + screen.Bounds.Height / 2 - 55, 300, 110),
                TopMost = true, BackColor = Color.DarkSlateBlue, ShowInTaskbar = false };
            label.Controls.Add(new Label { Text = screen.DeviceName, ForeColor = Color.White, Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 18, FontStyle.Bold) });
            var timer = new System.Windows.Forms.Timer { Interval = 2500 };
            timer.Tick += (_, _) => { timer.Stop(); timer.Dispose(); label.Close(); label.Dispose(); };
            label.Show(); timer.Start();
        }
    }
    void Rotate(bool portrait)
    {
        if (monitors.SelectedItem is not DisplayItem item) { status.Text = "Bitte zuerst Zielmonitor auswählen."; return; }
        var mode = new DEVMODE(); mode.dmSize = (ushort)Marshal.SizeOf<DEVMODE>();
        if (!EnumDisplaySettings(item.Device, ENUM_CURRENT_SETTINGS, ref mode)) { status.Text = "Anzeigeeinstellungen konnten nicht gelesen werden."; return; }
        uint desired = portrait ? DMDO_90 : DMDO_DEFAULT;
        if (mode.dmDisplayOrientation == desired) { status.Text = "Ausrichtung ist bereits eingestellt."; return; }
        bool swap = (mode.dmDisplayOrientation % 2) != (desired % 2);
        if (swap) (mode.dmPelsWidth, mode.dmPelsHeight) = (mode.dmPelsHeight, mode.dmPelsWidth);
        mode.dmDisplayOrientation = desired;
        mode.dmFields = DM_DISPLAYORIENTATION | DM_PELSWIDTH | DM_PELSHEIGHT | DM_POSITION;
        int test = ChangeDisplaySettingsEx(item.Device, ref mode, IntPtr.Zero, CDS_TEST, IntPtr.Zero);
        if (test != DISP_CHANGE_SUCCESSFUL) { status.Text = $"Drehung nicht unterstützt (Testcode {test})."; return; }
        int result = ChangeDisplaySettingsEx(item.Device, ref mode, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
        status.Text = result == 0 ? $"{item.Device}: {(portrait ? "Hochformat" : "Querformat")}" : $"Änderung fehlgeschlagen (Code {result}).";
        if (result == 0) BeginInvoke(new Action(RefreshMonitors));
    }

    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll", SetLastError = true)] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int modeNum, ref DEVMODE mode);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string device, ref DEVMODE mode, IntPtr hwnd, uint flags, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public uint dmFields;
        public int dmPositionX, dmPositionY;
        public uint dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency, dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
}
