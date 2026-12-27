using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Data = System.Collections.Generic.Dictionary<string, object>;

internal sealed class ShortcutCommand
{
    public readonly string Id;
    public readonly ToolStripMenuItem Item;
    public readonly Keys Default;
    public string Name { get { return Item.Text.Replace("&", "").TrimEnd('…'); } }
    /// <summary>The menu that holds the command, such as File.</summary>
    public string Menu { get { return Item.OwnerItem == null ? "" : Item.OwnerItem.Text.Replace("&", ""); } }

    public ShortcutCommand(string id, ToolStripMenuItem item, Keys shortcut)
    {
        Id = id;
        Item = item;
        Default = shortcut;
    }
}

internal static class Shortcuts
{
    public static Dictionary<string, Keys> Load(string path, IList<ShortcutCommand> commands)
    {
        if (!File.Exists(path)) return commands.ToDictionary(command => command.Id, command => command.Default);

        var saved = Model.Read(path) as Data;
        if (saved == null) throw new InvalidDataException();
        // One unusable entry must not discard the user's other shortcuts.
        var custom = new Dictionary<string, Keys>();
        foreach (var command in commands)
        {
            int encoded;
            if (!saved.ContainsKey(command.Id) || !int.TryParse(Model.Value(saved, command.Id), out encoded)) continue;
            var keys = (Keys)encoded;
            if (IsAllowed(keys) && (keys == Keys.None || !custom.ContainsValue(keys))) custom[command.Id] = keys;
        }
        // A command added in a newer version gives way when the user already uses its default key for something else.
        return commands.ToDictionary(command => command.Id, command =>
        {
            Keys keys;
            if (custom.TryGetValue(command.Id, out keys)) return keys;
            return custom.ContainsValue(command.Default) ? Keys.None : command.Default;
        });
    }

    public static void Save(string path, Dictionary<string, Keys> assignments)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        Model.Write(path, assignments.ToDictionary(pair => pair.Key, pair => (object)(int)pair.Value));
    }

    public static string Format(Keys keys)
    {
        if (keys == Keys.None) return "";
        string value = new KeysConverter().ConvertToInvariantString(keys);
        return value.Replace("Control+", "Ctrl+").Replace("Oemcomma", L.T("Virgül", "Comma")).Replace("OemPeriod", L.T("Nokta", "Period"));
    }

    public static bool TryParse(string value, out Keys keys)
    {
        keys = Keys.None;
        value = value.Trim();
        if (value.Length == 0) return true;
        string last = value.Substring(value.LastIndexOf('+') + 1).Trim();
        string prefix = value.Substring(0, value.LastIndexOf('+') + 1);
        if (new[] { ",", "Comma", "Virgül" }.Contains(last, StringComparer.OrdinalIgnoreCase)) value = prefix + "Oemcomma";
        if (new[] { ".", "Period", "Nokta" }.Contains(last, StringComparer.OrdinalIgnoreCase)) value = prefix + "OemPeriod";
        try { keys = (Keys)new KeysConverter().ConvertFromInvariantString(value); }
        catch (ArgumentException) { return false; }
        catch (FormatException) { return false; }
        catch (NotSupportedException) { return false; }
        return keys != Keys.None && IsAllowed(keys);
    }

    private static bool IsAllowed(Keys keys)
    {
        if (keys == Keys.None) return true;
        Keys key = keys & Keys.KeyCode;
        Keys modifiers = keys & Keys.Modifiers;
        bool function = key >= Keys.F1 && key <= Keys.F24;
        bool character = (key >= Keys.A && key <= Keys.Z) || (key >= Keys.D0 && key <= Keys.D9) ||
            key == Keys.Oemcomma || key == Keys.OemPeriod;
        if ((modifiers & ~(Keys.Control | Keys.Alt | Keys.Shift)) != 0 ||
            keys == (Keys.Alt | Keys.F4)) return false;
        if (character && IsReserved(key, modifiers)) return false;
        return function || (character && (modifiers & (Keys.Control | Keys.Alt)) != 0);
    }

    /// <summary>
    /// Alt (or Alt+Shift) with a letter or digit opens menus and presses buttons by their access keys,
    /// and Ctrl+A/C/V/X/Z/Y are the standard editing keys. Taking them over would break keyboard access.
    /// </summary>
    private static bool IsReserved(Keys key, Keys modifiers)
    {
        if ((modifiers & Keys.Control) == 0) return true;
        if (modifiers != Keys.Control) return false;
        return key == Keys.A || key == Keys.C || key == Keys.V || key == Keys.X || key == Keys.Y;
    }
}

internal sealed class ShortcutsDialog : Form
{
    private readonly ListBox list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
    private readonly TextBox input = new TextBox { Dock = DockStyle.Fill };
    private readonly IList<ShortcutCommand> commands;
    public readonly Dictionary<string, Keys> Assignments;

    public ShortcutsDialog(IList<ShortcutCommand> commands)
    {
        this.commands = commands;
        Assignments = commands.ToDictionary(command => command.Id, command => command.Item.ShortcutKeys);
        Text = L.T("Klavye kısayolları", "Keyboard shortcuts");
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = Ui.Scale(760, 455);
        MinimumSize = Ui.Scale(500, 350);
        Ui.KeepOnScreen(this);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 5 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        string tip = L.T("Bir komut seçin. Kısayol alanına Ctrl+Shift+P veya F8 gibi bir tuş yazın. Kısayolu kaldırmak için alanı boş bırakın.",
            "Choose a command. Type a shortcut such as Ctrl+Shift+P or F8. To remove its shortcut, leave the field blank.");
        list.AccessibleName = L.T("Komutlar ve kısayollar", "Commands and shortcuts");
        list.AccessibleDescription = tip;
        input.AccessibleName = L.T("Kısayol", "Shortcut");
        var apply = new Button { Text = L.T("Kısayolu &değiştir", "&Change shortcut"), AutoSize = true };
        var reset = new Button { Text = L.T("&Varsayılanlara dön", "Restore &defaults"), AutoSize = true };
        var save = new Button { Text = L.T("&Kaydet", "&Save"), AutoSize = true };
        var cancel = new Button { Text = L.T("İ&ptal", "C&ancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        buttons.Controls.Add(apply);
        buttons.Controls.Add(reset);
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        var instructions = new Label { Text = tip, AutoSize = true, Dock = DockStyle.Fill };
        layout.Controls.Add(instructions, 0, 0);
        layout.SizeChanged += delegate
        {
            instructions.MaximumSize = new System.Drawing.Size(System.Math.Max(200, layout.DisplayRectangle.Width - 6), 0);
        };
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(new Label { Text = L.T("Kı&sayol", "S&hortcut"), AutoSize = true }, 0, 2);
        layout.Controls.Add(input, 0, 3);
        layout.Controls.Add(buttons, 0, 4);
        Controls.Add(layout);

        list.SelectedIndexChanged += delegate
        {
            if (switching || list.SelectedIndex == shownIndex) return;
            // Keep a shortcut that was typed but not yet applied before moving to another command.
            if (shownIndex >= 0 && input.Text.Trim() != Shortcuts.Format(Assignments[commands[shownIndex].Id]))
            {
                int next = list.SelectedIndex;
                switching = true;
                list.SelectedIndex = shownIndex;
                bool applied = ApplySelected();
                if (applied) list.SelectedIndex = next;
                switching = false;
                if (!applied) return;
            }
            shownIndex = list.SelectedIndex;
            if (shownIndex >= 0) input.Text = Shortcuts.Format(Assignments[commands[shownIndex].Id]);
        };
        apply.Click += delegate { ApplySelected(); };
        input.KeyDown += delegate(object sender, KeyEventArgs args)
        {
            if (args.KeyData != Keys.Enter) return;
            args.SuppressKeyPress = true;
            ApplySelected();
        };
        save.Click += delegate { if (ApplySelected()) DialogResult = DialogResult.OK; };
        reset.Click += delegate
        {
            foreach (var command in commands) Assignments[command.Id] = command.Default;
            Populate(list.SelectedIndex);
            Speech.Announce(reset, L.T("Varsayılan kısayollar hazırlandı. Uygulamak için Kaydet’i seçin.",
                "Default shortcuts are ready. Choose Save to apply them."));
        };
        CancelButton = cancel;
        Populate(0);
        Shown += delegate { list.Focus(); };
    }

    private string Row(ShortcutCommand command)
    {
        string shortcut = Shortcuts.Format(Assignments[command.Id]);
        return command.Name + " — " + (shortcut.Length > 0 ? shortcut : L.T("Kısayol yok", "No shortcut")) +
            (command.Menu.Length > 0 ? " (" + string.Format(L.T("{0} menüsü", "{0} menu"), command.Menu) + ")" : "");
    }

    private int shownIndex = -1;
    private bool switching;

    private void Populate(int index)
    {
        switching = true;
        list.Items.Clear();
        foreach (var command in commands) list.Items.Add(Row(command));
        list.SelectedIndex = Math.Max(0, index);
        shownIndex = list.SelectedIndex;
        input.Text = Shortcuts.Format(Assignments[commands[shownIndex].Id]);
        switching = false;
    }

    private bool ApplySelected()
    {
        int index = list.SelectedIndex;
        var command = commands[index];
        Keys keys;
        if (!Shortcuts.TryParse(input.Text, out keys))
        {
            MessageBox.Show(this, L.T("F1–F24 veya Ctrl ile birlikte bir harf ya da rakam kullanın. Örnek: Ctrl+Shift+P. Alt+harf menüler için, Ctrl+A, C, V, X ve Y düzenleme için ayrılmıştır.",
                "Use F1–F24 or combine Ctrl with a letter or number. Example: Ctrl+Shift+P. Alt+letter is reserved for menus, and Ctrl+A, C, V, X and Y for editing."),
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            input.Focus();
            return false;
        }
        var conflict = keys == Keys.None ? null : commands.FirstOrDefault(other => other != command && Assignments[other.Id] == keys);
        if (conflict != null)
        {
            MessageBox.Show(this, string.Format(L.T("{0} zaten {1} komutuna atanmış.", "{0} is already assigned to {1}."),
                Shortcuts.Format(keys), conflict.Name), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            input.Focus();
            return false;
        }
        bool changed = Assignments[command.Id] != keys;
        Assignments[command.Id] = keys;
        list.Items[index] = Row(command);
        input.Text = Shortcuts.Format(keys);
        if (changed)
            Speech.Announce(input, keys == Keys.None
                ? string.Format(L.T("{0} komutunun kısayolu kaldırıldı.", "Shortcut removed from {0}."), command.Name)
                : string.Format(L.T("{0} komutunun kısayolu {1} oldu.", "{0} now uses {1}."), command.Name, Shortcuts.Format(keys)));
        return true;
    }
}
