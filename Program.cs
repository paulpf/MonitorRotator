using System.Runtime.InteropServices;
using System.Text.Json;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;
using Velopack;
using Velopack.Sources;

namespace MonitorRotator;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        VelopackApp.Build().Run();
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class DisplayItem
{
    public string Device { get; init; } = "";
    public string Label { get; init; } = "";
    public Rectangle Bounds { get; init; }
    public override string ToString() => Label;
}

internal sealed record Settings
{
    public string Device { get; init; } = "";
    public Hotkeys Hotkeys { get; init; } = new();
}

internal sealed class MainForm : Form
{
    const int WM_HOTKEY = 0x0312;
    const uint MOD_CONTROL = 0x0002, MOD_ALT = 0x0001, MOD_SHIFT = 0x0004, MOD_NOREPEAT = 0x4000;
    const int ERROR_HOTKEY_ALREADY_REGISTERED = 1409;
    const int ENUM_CURRENT_SETTINGS = -1;
    const int DISP_CHANGE_SUCCESSFUL = 0;
    const uint CDS_TEST = 0x00000002, CDS_UPDATEREGISTRY = 0x00000001;
    const uint DM_POSITION = 0x00000020, DM_DISPLAYORIENTATION = 0x00000080;
    const uint DM_PELSWIDTH = 0x00080000, DM_PELSHEIGHT = 0x00100000;
    const uint DMDO_DEFAULT = 0, DMDO_90 = 1, DMDO_270 = 3;
    const string AppName = "MonitorRotator";
    const string PortraitText = "Hochformat", LandscapeText = "Querformat", InvertedPortraitText = "Hochformat 180° gedreht";

    readonly ComboBox monitors = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 370 };
    readonly Button refreshButton = new() { Text = "Aktualisieren", AutoSize = true };
    readonly Button identifyButton = new() { Text = "Identifizieren", AutoSize = true };
    readonly Button portraitButton = new() { AutoSize = true };
    readonly Button landscapeButton = new() { AutoSize = true };
    readonly Button invertedPortraitButton = new() { AutoSize = true };
    readonly Button hotkeysButton = new() { Text = "Hotkeys einstellen", AutoSize = true };
    readonly ToolStripMenuItem landscapeMenuItem = new(LandscapeText);
    readonly ToolStripMenuItem portraitMenuItem = new(PortraitText);
    readonly ToolStripMenuItem invertedPortraitMenuItem = new(InvertedPortraitText);
    readonly ToolStripMenuItem checkUpdatesMenuItem = new("Nach Updates suchen");
    readonly Button checkUpdatesButton = new() { Text = "Nach Updates suchen", AutoSize = true };
    readonly UpdateManager updateManager = new(new GithubSource("https://github.com/paulpf/MonitorRotator", null, false));
    readonly Label status = new() { AutoSize = true, MaximumSize = new Size(450, 0), Text = "Monitor auswählen." };
    readonly NotifyIcon tray;
    readonly CheckBox autoStart = new() { Text = "Mit Windows starten (im Infobereich)", AutoSize = true };
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    bool exiting;
    bool refreshingMonitors;
    bool editingHotkeys;
    Settings settings = new();
    readonly Dictionary<Keys, int> registeredHotkeys = new();
    readonly string settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorRotator", "settings.json");

    public MainForm()
    {
        Text = AppName;
        ClientSize = new Size(490, 330);
        MinimumSize = new Size(510, 380);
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
        layout.Controls.Add(invertedPortraitButton);
        layout.Controls.Add(hotkeysButton);
        layout.Controls.Add(checkUpdatesButton);
        layout.Controls.Add(autoStart);
        layout.Controls.Add(status);
        return layout;
    }

    NotifyIcon CreateTrayIcon()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Öffnen", null, (_, _) => ShowWindow());
        menu.Items.Add(landscapeMenuItem);
        menu.Items.Add(portraitMenuItem);
        menu.Items.Add(invertedPortraitMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(checkUpdatesMenuItem);
        menu.Items.Add(new ToolStripSeparator());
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
        monitors.SelectedIndexChanged += (_, _) => { if (!refreshingMonitors) SaveMonitor(); };
        refreshButton.Click += (_, _) => RefreshMonitors();
        identifyButton.Click += (_, _) => Identify();
        portraitButton.Click += (_, _) => Rotate(DMDO_90);
        landscapeButton.Click += (_, _) => Rotate(DMDO_DEFAULT);
        invertedPortraitButton.Click += (_, _) => Rotate(DMDO_270);
        hotkeysButton.Click += (_, _) => EditHotkeys();
        landscapeMenuItem.Click += (_, _) => Rotate(DMDO_DEFAULT);
        portraitMenuItem.Click += (_, _) => Rotate(DMDO_90);
        invertedPortraitMenuItem.Click += (_, _) => Rotate(DMDO_270);
        checkUpdatesButton.Click += async (_, _) => await CheckForUpdatesAsync();
        checkUpdatesMenuItem.Click += async (_, _) => await CheckForUpdatesAsync();
        tray.ContextMenuStrip!.Opening += (_, _) => UpdateOrientationMenu();
        tray.DoubleClick += (_, _) => ShowWindow();
    }

    void WireFormEvents()
    {
        Load += (_, _) =>
        {
            autoStart.Checked = IsAutoStartEnabled();
            string? loadError = LoadSettings();
            RefreshMonitors();
            if (monitors.SelectedItem is DisplayItem display)
                status.Text = $"Ausgewählt: {display.Device}";
            var errors = new List<string>();
            if (loadError is not null)
                errors.Add(loadError);
            foreach (var binding in settings.Hotkeys.Bindings)
                if (RegisterBinding(binding) is string error)
                    errors.Add(error);
            UpdateHotkeyLabels();
            if (errors.Count > 0)
            {
                status.Text = string.Join(Environment.NewLine, errors);
                if (StartsInTray())
                    tray.ShowBalloonTip(5000, "Hotkeys und Einstellungen", status.Text, ToolTipIcon.Warning);
            }
        };
        Shown += (_, _) =>
        {
            if (StartsInTray())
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
            if (IsHandleCreated)
                ReleaseBindings(registeredHotkeys.Keys.ToArray());
            tray.Dispose();
        };
    }

    static bool StartsInTray() =>
        Environment.GetCommandLineArgs().Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));

    void ShowWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    void ShowUpdateMessage(string message, MessageBoxIcon icon)
    {
        status.Text = message;
        // Ein verstecktes Fenster (Tray-Betrieb) darf nicht als Owner dienen.
        IWin32Window? owner = Visible ? this : null;
        MessageBox.Show(owner, message, "Updates", MessageBoxButtons.OK, icon);
    }

    async Task CheckForUpdatesAsync()
    {
        if (!updateManager.IsInstalled)
        {
            ShowUpdateMessage("Updates sind erst nach Installation über das Setup verfügbar.", MessageBoxIcon.Information);
            return;
        }

        checkUpdatesButton.Enabled = false;
        checkUpdatesMenuItem.Enabled = false;
        try
        {
            status.Text = "Suche nach Updates ...";
            var update = await updateManager.CheckForUpdatesAsync();
            if (update is null)
            {
                ShowUpdateMessage($"MonitorRotator ist auf dem neuesten Stand (Version {updateManager.CurrentVersion}).", MessageBoxIcon.Information);
                return;
            }

            var answer = MessageBox.Show(
                this,
                $"Version {update.TargetFullRelease.Version} ist verfügbar. Jetzt herunterladen und installieren?",
                "Update verfügbar",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);
            if (answer != DialogResult.Yes)
            {
                status.Text = "Update nicht installiert.";
                return;
            }

            status.Text = $"Lade Version {update.TargetFullRelease.Version} herunter ...";
            await updateManager.DownloadUpdatesAsync(update);
            updateManager.ApplyUpdatesAndRestart(update);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            ShowUpdateMessage("Update-Quelle nicht erreichbar (404). Das GitHub-Repository ist privat oder hat keine Releases; die Update-Prüfung funktioniert nur mit einem öffentlichen Repository.", MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            ShowUpdateMessage("Update fehlgeschlagen: " + ex.Message, MessageBoxIcon.Error);
        }
        finally
        {
            checkUpdatesButton.Enabled = true;
            checkUpdatesMenuItem.Enabled = true;
        }
    }

    void UpdateOrientationMenu(uint? orientation = null)
    {
        landscapeMenuItem.Checked = false;
        portraitMenuItem.Checked = false;
        invertedPortraitMenuItem.Checked = false;

        if (monitors.SelectedItem is not DisplayItem item)
            return;

        uint currentOrientation;
        if (orientation.HasValue)
        {
            currentOrientation = orientation.Value;
        }
        else
        {
            var mode = new DEVMODE { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };
            if (!EnumDisplaySettings(item.Device, ENUM_CURRENT_SETTINGS, ref mode))
                return;
            currentOrientation = mode.dmDisplayOrientation;
        }

        switch (currentOrientation)
        {
            case DMDO_DEFAULT:
                landscapeMenuItem.Checked = true;
                break;
            case DMDO_90:
                portraitMenuItem.Checked = true;
                break;
            case DMDO_270:
                invertedPortraitMenuItem.Checked = true;
                break;
        }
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
    void EditHotkeys()
    {
        using var dialog = new HotkeyDialog(settings.Hotkeys, ApplyHotkeys);
        editingHotkeys = true;
        try { dialog.ShowDialog(this); }
        finally { editingHotkeys = false; }
    }

    static string? ValidateHotkeys(Hotkeys hotkeys)
    {
        if (!hotkeys.Bindings.All(Hotkeys.IsSupported))
            return "Bitte für jede Ausrichtung eine gültige Tastenkombination auswählen.";
        var duplicate = hotkeys.Bindings.GroupBy(binding => binding).FirstOrDefault(group => group.Count() > 1);
        return duplicate is null ? null : $"{Hotkeys.Format(duplicate.Key)} ist mehreren Ausrichtungen zugewiesen.";
    }

    string? ApplyHotkeys(Hotkeys hotkeys)
    {
        if (ValidateHotkeys(hotkeys) is string validationError)
            return validationError;

        // Keep existing registrations until every new combination is reserved and saved.
        var staged = new List<Keys>();
        foreach (var binding in hotkeys.Bindings)
        {
            if (registeredHotkeys.ContainsKey(binding))
                continue;
            if (RegisterBinding(binding) is string error)
                return JoinErrors(error, ReleaseBindings(staged));
            staged.Add(binding);
        }

        if (SaveSettings(settings with { Hotkeys = hotkeys }) is string saveError)
            return JoinErrors(saveError, ReleaseBindings(staged));

        var obsolete = registeredHotkeys.Keys.Except(hotkeys.Bindings).ToArray();
        status.Text = ReleaseBindings(obsolete) ?? "Hotkeys übernommen.";
        UpdateHotkeyLabels();
        return null;
    }

    static string JoinErrors(string error, string? cleanupError) =>
        cleanupError is null ? error : error + Environment.NewLine + cleanupError;

    static uint NativeModifiers(Keys binding)
    {
        uint modifiers = 0;
        if (binding.HasFlag(Keys.Control)) modifiers |= MOD_CONTROL;
        if (binding.HasFlag(Keys.Alt)) modifiers |= MOD_ALT;
        if (binding.HasFlag(Keys.Shift)) modifiers |= MOD_SHIFT;
        return modifiers;
    }

    string? RegisterBinding(Keys binding)
    {
        int id = 101;
        while (registeredHotkeys.ContainsValue(id))
            id++;
        if (!RegisterHotKey(Handle, id, NativeModifiers(binding) | MOD_NOREPEAT, (uint)(binding & Keys.KeyCode)))
        {
            int error = Marshal.GetLastPInvokeError();
            return error == ERROR_HOTKEY_ALREADY_REGISTERED
                ? $"{Hotkeys.Format(binding)} ist bereits belegt."
                : $"{Hotkeys.Format(binding)} konnte nicht registriert werden (Windows-Fehler {error}).";
        }
        registeredHotkeys.Add(binding, id);
        return null;
    }

    string? ReleaseBindings(IEnumerable<Keys> bindings)
    {
        var errors = new List<string>();
        foreach (var binding in bindings)
        {
            if (registeredHotkeys.Remove(binding, out int id) && !UnregisterHotKey(Handle, id))
                errors.Add($"{Hotkeys.Format(binding)} konnte nicht freigegeben werden (Windows-Fehler {Marshal.GetLastPInvokeError()}).");
        }
        return errors.Count == 0 ? null : string.Join(Environment.NewLine, errors);
    }

    void UpdateHotkeyLabels()
    {
        string Label(string text, Keys binding) =>
            registeredHotkeys.ContainsKey(binding) ? $"{text} ({Hotkeys.Format(binding)})" : text;

        portraitButton.Text = Label(PortraitText, settings.Hotkeys.Portrait);
        landscapeButton.Text = Label(LandscapeText, settings.Hotkeys.Landscape);
        invertedPortraitButton.Text = Label(InvertedPortraitText, settings.Hotkeys.InvertedPortrait);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && !editingHotkeys)
        {
            int id = m.WParam.ToInt32();
            long keyData = m.LParam.ToInt64();
            bool Matches(Keys binding) =>
                registeredHotkeys.TryGetValue(binding, out int currentId) && id == currentId &&
                (keyData & ~(long)MOD_NOREPEAT) == (((long)(binding & Keys.KeyCode) << 16) | NativeModifiers(binding));

            if (Matches(settings.Hotkeys.Portrait)) Rotate(DMDO_90);
            else if (Matches(settings.Hotkeys.Landscape)) Rotate(DMDO_DEFAULT);
            else if (Matches(settings.Hotkeys.InvertedPortrait)) Rotate(DMDO_270);
        }
        base.WndProc(ref m);
    }
    void RefreshMonitors()
    {
        string saved = (monitors.SelectedItem as DisplayItem)?.Device ?? settings.Device;
        refreshingMonitors = true;
        try
        {
            monitors.Items.Clear();
            foreach (var screen in Screen.AllScreens)
            {
                monitors.Items.Add(new DisplayItem { Device = screen.DeviceName, Bounds = screen.Bounds,
                    Label = $"{screen.DeviceName}  ({screen.Bounds.Width} x {screen.Bounds.Height}){(screen.Primary ? "  [Primär]" : "")}" });
            }
            for (int i = 0; i < monitors.Items.Count; i++)
                if (((DisplayItem)monitors.Items[i]!).Device == saved) { monitors.SelectedIndex = i; break; }
        }
        finally { refreshingMonitors = false; }
        if (monitors.SelectedIndex < 0) status.Text = "Bitte Zielmonitor auswählen. Gespeicherter Monitor eventuell nicht verbunden.";
    }

    string? LoadSettings()
    {
        try
        {
            var loaded = JsonSerializer.Deserialize<Settings>(File.ReadAllText(settingsPath))
                ?? throw new JsonException("Die Einstellungsdatei ist leer.");
            settings = loaded;
            if (loaded.Hotkeys is not null && ValidateHotkeys(loaded.Hotkeys) is null)
                return null;
            settings = loaded with { Hotkeys = new() };
            return "Ungültige gespeicherte Hotkeys. Die Standard-Hotkeys werden verwendet.";
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return "Einstellungen konnten nicht gelesen werden: " + ex.Message;
        }
    }

    string? SaveSettings(Settings updated)
    {
        string directory = Path.GetDirectoryName(settingsPath)!;
        string tempPath = Path.Combine(directory, Path.GetRandomFileName());
        bool tempCreated = false;
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write))
            {
                tempCreated = true;
                JsonSerializer.Serialize(stream, updated);
            }
            File.Move(tempPath, settingsPath, overwrite: true);
            settings = updated;
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            string error = "Speichern fehlgeschlagen: " + ex.Message;
            try { if (tempCreated) File.Delete(tempPath); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                error = JoinErrors(error, "Temporäre Einstellungsdatei konnte nicht gelöscht werden: " + cleanup.Message);
            }
            return error;
        }
    }

    void SaveMonitor()
    {
        if (monitors.SelectedItem is not DisplayItem item) return;
        status.Text = SaveSettings(settings with { Device = item.Device }) ?? $"Ausgewählt: {item.Device}";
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
    void Rotate(uint desiredOrientation)
    {
        if (monitors.SelectedItem is not DisplayItem item) { status.Text = "Bitte zuerst Zielmonitor auswählen."; return; }
        var mode = new DEVMODE(); mode.dmSize = (ushort)Marshal.SizeOf<DEVMODE>();
        if (!EnumDisplaySettings(item.Device, ENUM_CURRENT_SETTINGS, ref mode)) { status.Text = "Anzeigeeinstellungen konnten nicht gelesen werden."; return; }
        if (mode.dmDisplayOrientation == desiredOrientation) { status.Text = "Ausrichtung ist bereits eingestellt."; return; }
        bool swap = (mode.dmDisplayOrientation % 2) != (desiredOrientation % 2);
        if (swap) (mode.dmPelsWidth, mode.dmPelsHeight) = (mode.dmPelsHeight, mode.dmPelsWidth);
        mode.dmDisplayOrientation = desiredOrientation;
        mode.dmFields = DM_DISPLAYORIENTATION | DM_PELSWIDTH | DM_PELSHEIGHT | DM_POSITION;
        int test = ChangeDisplaySettingsEx(item.Device, ref mode, IntPtr.Zero, CDS_TEST, IntPtr.Zero);
        if (test != DISP_CHANGE_SUCCESSFUL) { status.Text = $"Drehung nicht unterstützt (Testcode {test})."; return; }
        int result = ChangeDisplaySettingsEx(item.Device, ref mode, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
        string orientation = desiredOrientation switch
        {
            DMDO_DEFAULT => "Querformat",
            DMDO_90 => "Hochformat",
            DMDO_270 => "Hochformat 180° gedreht",
            _ => "Ausrichtung"
        };
        status.Text = result == 0 ? $"{item.Device}: {orientation}" : $"Änderung fehlgeschlagen (Code {result}).";
        if (result == 0)
        {
            UpdateOrientationMenu(desiredOrientation);
            BeginInvoke(new Action(RefreshMonitors));
        }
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
