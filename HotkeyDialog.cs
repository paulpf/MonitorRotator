namespace MonitorRotator;

internal sealed record Hotkeys
{
    public Keys Portrait { get; init; } = Keys.Control | Keys.Shift | Keys.H;
    public Keys Landscape { get; init; } = Keys.Control | Keys.Shift | Keys.Q;
    public Keys InvertedPortrait { get; init; } = Keys.Control | Keys.Shift | Keys.U;

    internal Keys[] Bindings => [Portrait, Landscape, InvertedPortrait];

    internal static readonly Keys[] Modifiers =
    [
        Keys.Control | Keys.Alt, Keys.Control, Keys.Alt, Keys.Control | Keys.Shift,
        Keys.Alt | Keys.Shift, Keys.Control | Keys.Alt | Keys.Shift
    ];

    internal static readonly Keys[] KeyCodes = Enumerable.Range((int)Keys.A, 26)
        .Concat(Enumerable.Range((int)Keys.D0, 10))
        .Concat(Enumerable.Range((int)Keys.F1, 11))
        .Select(key => (Keys)key).ToArray();

    public static bool IsSupported(Keys binding) =>
        Modifiers.Contains(binding & Keys.Modifiers) && KeyCodes.Contains(binding & Keys.KeyCode);

    public static string FormatModifiers(Keys modifiers)
    {
        var names = new List<string>(3);
        if (modifiers.HasFlag(Keys.Control)) names.Add("Strg");
        if (modifiers.HasFlag(Keys.Alt)) names.Add("Alt");
        if (modifiers.HasFlag(Keys.Shift)) names.Add("Umschalt");
        return string.Join("+", names);
    }

    public static string FormatKey(Keys key) =>
        key is >= Keys.D0 and <= Keys.D9 ? (key - Keys.D0).ToString() : key.ToString();

    public static string Format(Keys binding) =>
        $"{FormatModifiers(binding & Keys.Modifiers)}+{FormatKey(binding & Keys.KeyCode)}";
}

internal sealed class HotkeyDialog : Form
{
    public HotkeyDialog(Hotkeys current, Func<Hotkeys, string?> apply)
    {
        Text = "Hotkeys einstellen";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new TableLayoutPanel { AutoSize = true, Padding = new Padding(12), ColumnCount = 3 };
        var portrait = AddBinding(layout, "Hochformat", current.Portrait);
        var landscape = AddBinding(layout, "Querformat", current.Landscape);
        var inverted = AddBinding(layout, "Hochformat 180° gedreht", current.InvertedPortrait);

        var save = new Button { Text = "Übernehmen", AutoSize = true };
        var cancel = new Button { Text = "Abbrechen", AutoSize = true, DialogResult = DialogResult.Cancel };
        var actions = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, WrapContents = false };
        actions.Controls.Add(save);
        actions.Controls.Add(cancel);
        layout.Controls.Add(actions);
        layout.SetColumnSpan(actions, 3);
        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;

        save.Click += (_, _) =>
        {
            string? error = apply(new Hotkeys
            {
                Portrait = portrait(),
                Landscape = landscape(),
                InvertedPortrait = inverted()
            });
            if (error is not null)
                MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else
                DialogResult = DialogResult.OK;
        };
    }

    static Func<Keys> AddBinding(TableLayoutPanel layout, string label, Keys binding)
    {
        var modifiers = CreateChoice(Hotkeys.Modifiers, binding & Keys.Modifiers, Hotkeys.FormatModifiers, 150);
        var key = CreateChoice(Hotkeys.KeyCodes, binding & Keys.KeyCode, Hotkeys.FormatKey, 65);
        modifiers.AccessibleName = $"{label}: Zusatztasten";
        key.AccessibleName = $"{label}: Taste";
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
        layout.Controls.Add(modifiers);
        layout.Controls.Add(key);
        return () => (Keys)(modifiers.SelectedItem ?? Keys.None) | (Keys)(key.SelectedItem ?? Keys.None);
    }

    static ComboBox CreateChoice(Keys[] options, Keys selected, Func<Keys, string> format, int width)
    {
        var choice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FormattingEnabled = true, Width = width };
        choice.Format += (_, e) => { if (e.ListItem is Keys key) e.Value = format(key); };
        foreach (var option in options)
            choice.Items.Add(option);
        choice.SelectedItem = selected;
        return choice;
    }
}
