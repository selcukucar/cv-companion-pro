using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Data = System.Collections.Generic.Dictionary<string, object>;

internal static class NativeMethods
{
    private const int AnyProcess = -1;
    private static readonly IntPtr Broadcast = (IntPtr)0xffff;
    public static readonly int ShowExisting = RegisterWindowMessage("OzgecmisAsistani.Desktop.Show");

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")]
    private static extern IntPtr GetLastActivePopup(IntPtr window);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);

    /// <summary>Asks the running copy to come to the front.</summary>
    public static bool ShowRunningCopy()
    {
        if (ShowExisting == 0) return false;
        AllowSetForegroundWindow(AnyProcess);
        return PostMessage(Broadcast, ShowExisting, IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>Activates the window, or the dialog it is showing, so focus lands where the user can work.</summary>
    public static void Activate(IntPtr window) { SetForegroundWindow(GetLastActivePopup(window)); }
}

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        bool first;
        L.Initialize();
        using (var mutex = new Mutex(true, @"Local\OzgecmisAsistani.Desktop", out first))
        {
            if (!first)
            {
                // Bring the open window forward instead of leaving the user with a message about it.
                if (!NativeMethods.ShowRunningCopy())
                    MessageBox.Show(L.T("Öz Geçmiş Asistanı zaten açık.", "CV Assistant is already open."), L.T("Öz Geçmiş Asistanı", "CV Assistant"));
                return;
            }
            // Every change is saved as it is made, so an unexpected error does not have to end the session.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                MessageBox.Show(L.T("Beklenmeyen bir hata oluştu. Kaydedilmiş taslaklarınız etkilenmedi; çalışmaya devam edebilirsiniz. ",
                    "An unexpected error occurred. Your saved drafts are not affected and you can keep working. ") + e.Exception.Message,
                    AppInfo.Product, MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var editor = new Editor { Icon = icon })
                Application.Run(editor);
        }
    }
}

internal sealed class Editor : Form
{
    private readonly string directory = AppPaths.Data;
    private readonly ComboBox drafts = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = L.T("Etkin taslak", "Active draft"), Dock = DockStyle.Fill };
    private readonly ListBox sections = new ListBox { AccessibleName = L.T("CV bölümleri", "CV sections"), Dock = DockStyle.Fill };
    private readonly ListBox entries = new ListBox { AccessibleName = L.T("Bölüm kayıtları", "Section entries"), Dock = DockStyle.Fill };
    private readonly List<ShortcutCommand> commands = new List<ShortcutCommand>();
    private readonly Button edit, add, remove, up, down;
    private readonly Label sectionsCaption = new Label { AutoSize = true };
    private readonly Label sectionHint = new Label { AutoSize = true };
    private Font headingFont;
    private string ShortcutsPath { get { return Path.Combine(directory, "kisayollar.json"); } }
    private readonly Label sectionTitle = new Label { AutoSize = true };
    private readonly Label status = new Label { AutoSize = true, AccessibleRole = AccessibleRole.StatusBar };
    private readonly Dictionary<Data, DeletedRecord> lastDeletion = new Dictionary<Data, DeletedRecord>();

    private sealed class DeletedRecord
    {
        public readonly Section Section;
        public readonly int Index;
        public readonly Data Record;

        public DeletedRecord(Section section, int index, Data record)
        {
            Section = section;
            Index = index;
            Record = record;
        }
    }

    private Preferences preferences = new Preferences();
    private Font customFont;
    private string ApiKeysPath { get { return AppPaths.ApiKeys; } }
    private string PreferencesPath { get { return AppPaths.Preferences; } }

    private List<Data> documents = new List<Data>();
    private int active;
    private bool rendering, loadFailed, checkingUpdates;
    private readonly System.Windows.Forms.Timer announceTimer = new System.Windows.Forms.Timer { Interval = 150 };
    private string lastOperation = "", pendingMessage;
    private bool pendingConfirm;
    private readonly string[] sectionTexts = new string[Model.Sections.Length];
    private string Library { get { return Path.Combine(directory, "taslaklar.json"); } }
    private string LibraryBackup { get { return Library + ".bak"; } }
    private string OutputLanguage
    {
        get
        {
            string language = Model.Value(documents[active], "outputLanguage");
            return language == "tr" || language == "en" ? language : L.Language;
        }
    }
    private Data Cv { get { return (Data)documents[active]["data"]; } }
    private Section Current { get { return (Section)sections.SelectedItem; } }
    private List<Data> Rows { get { return (List<Data>)Cv[Current.Key]; } }
    /// <summary>The selected entry, or -1 when nothing or the "add a new entry" row at the end of the list is selected.</summary>
    private int SelectedRow { get { return Current.Key != "form" && entries.SelectedIndex < Rows.Count ? entries.SelectedIndex : -1; } }

    public Editor()
    {
        Text = AppInfo.Product + " " + AppInfo.DisplayVersion;
        if (AppPaths.Portable) Text += L.T(" (Taşınabilir)", " (Portable)");
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = Ui.Scale(900, 560);
        MinimumSize = Ui.Scale(700, 450);
        Ui.KeepOnScreen(this);
        announceTimer.Tick += delegate { SpeakPending(); };
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont;
        var menu = new MenuStrip { AccessibleName = L.T("Ana menü", "Main menu"), TabStop = false };
        // Access keys are unique within each menu and across the main window (menu bar, labels and buttons).
        var file = new ToolStripMenuItem(L.T("&Dosya", "&File"));
        Command(file, "new", L.T("&Yeni taslak", "&New draft"), Keys.Control | Keys.N, NewDraft);
        Command(file, "rename", L.T("Taslağı yeniden &adlandır…", "&Rename draft…"), Keys.F2, Rename);
        Command(file, "duplicate", L.T("Etkin taslağı &çoğalt…", "D&uplicate active draft…"), Keys.Control | Keys.Shift | Keys.N, DuplicateDraft);
        Command(file, "deleteDraft", L.T("Etkin taslağı &sil…", "Delete active dra&ft…"), Keys.None, DeleteDraft);
        Command(file, "outputLanguage", L.T("CV çıktı di&li…", "CV output &language…"), Keys.None, ChooseOutputLanguage);
        Command(file, "import", L.T("JSON &içe aktar…", "&Import JSON…"), Keys.Control | Keys.O, Import);
        Command(file, "backup", L.T("JSON y&edekle…", "&Back up as JSON…"), Keys.Control | Keys.Shift | Keys.S, () => Export(ExportFormat.Json));
        Command(file, "text", L.T("&Düz metin olarak dışa aktar…", "Export as plain &text…"), Keys.Control | Keys.S, () => Export(ExportFormat.Text));
        Command(file, "word", L.T("&Word olarak dışa aktar…", "Export to &Word…"), Keys.Control | Keys.Shift | Keys.W, () => Export(ExportFormat.Word));
        Command(file, "pdf", L.T("&PDF olarak dışa aktar…", "Export to &PDF…"), Keys.Control | Keys.Shift | Keys.P, () => Export(ExportFormat.Pdf));
        Command(file, "exit", L.T("Çı&kış", "E&xit"), Keys.None, Close);
        var editMenu = new ToolStripMenuItem(L.T("Dü&zen", "&Edit"));
        Command(editMenu, "undo", L.T("&Son silinen kaydı geri al", "&Undo last entry deletion"), Keys.Control | Keys.Z, UndoDelete);
        Command(editMenu, "find", L.T("CV’de &ara…", "&Find in CV…"), Keys.Control | Keys.F, FindInCv);
        Command(editMenu, "duplicateEntry", L.T("Seçili kaydı ç&oğalt", "&Duplicate selected entry"), Keys.Control | Keys.D, DuplicateEntry);
        var view = new ToolStripMenuItem(L.T("&Görünüm", "&View"));
        Command(view, "whereAmI", L.T("&Neredeyim?", "&Where am I?"), Keys.F5, WhereAmI);
        Command(view, "sections", L.T("&Bölümlere git", "Go to &sections"), Keys.F3, () => sections.Focus());
        Command(view, "preview", L.T("&Düz metin önizlemesi", "Plain text &preview"), Keys.F4, Preview);
        Command(view, "status", L.T("&Son işlem durumu", "&Last operation status"), Keys.F6, () => ReadText(L.T("Son işlem durumu", "Last operation status"), lastOperation));
        var tools = new ToolStripMenuItem(L.T("&Araçlar", "&Tools"));
        Command(tools, "review", L.T("&CV denetimi", "&Review CV"), Keys.F7, Review);
        Command(tools, "settings", L.T("&Ayarlar…", "&Settings…"), Keys.Control | Keys.Oemcomma, OpenPreferences);
        Command(tools, "summary", L.T("Yapay zekâ ile &özet öner…", "Suggest summary with &AI…"), Keys.Control | Keys.G, SuggestSummary);
        Command(tools, "job", L.T("İş &ilanını karşılaştır…", "Compare &job posting…"), Keys.F9, CompareJobPosting);
        var help = new ToolStripMenuItem(L.T("&Yardım", "&Help"));
        Command(help, "guide", L.T("&Kullanım kılavuzu", "&User guide"), Keys.F1, Help);
        Command(help, "shortcuts", L.T("Klavye kısa&yolları…", "&Keyboard shortcuts…"), Keys.None, OpenShortcuts);
        Command(help, "feedback", L.T("&Geri bildirim…", "&Feedback…"), Keys.None, OpenFeedback);
        Command(help, "updates", L.T("Gün&cellemeleri denetle…", "Check for up&dates…"), Keys.None, CheckForUpdates);
        Command(help, "about", L.T("&Hakkında", "&About"), Keys.None, About);
        menu.Items.AddRange(new ToolStripItem[] { file, editMenu, view, tools, help });
        MainMenuStrip = menu;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(22, 16, 22, 14) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(new Label {
            Text = L.T("&Etkin taslak", "&Active draft"), AutoSize = true, TabIndex = 0,
            Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 10, 15)
        }, 0, 0);
        drafts.Margin = new Padding(10, 0, 0, 15);
        layout.Controls.Add(drafts, 1, 0);
        drafts.TabIndex = 1;

        sectionsCaption.Text = L.T("CV &bölümleri", "CV &sections");
        sectionsCaption.TabIndex = 2;
        sectionsCaption.Margin = new Padding(0, 0, 10, 6);
        sectionTitle.Margin = new Padding(10, 0, 0, 6);
        layout.Controls.Add(sectionsCaption, 0, 1);
        layout.Controls.Add(sectionTitle, 1, 1);

        sections.IntegralHeight = entries.IntegralHeight = false;
        sections.HorizontalScrollbar = entries.HorizontalScrollbar = true;
        sections.Margin = new Padding(0, 0, 10, 0);
        layout.Controls.Add(sections, 0, 2);
        sections.TabIndex = 3;
        var detail = new TableLayoutPanel {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(10, 0, 0, 0), TabIndex = 4
        };
        detail.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detail.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        detail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sectionHint.Dock = DockStyle.Fill;
        sectionHint.Margin = new Padding(0, 0, 0, 8);
        entries.Margin = Padding.Empty;
        detail.Controls.Add(sectionHint, 0, 0);
        detail.Controls.Add(entries, 0, 1);
        layout.Controls.Add(detail, 1, 2);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, TabIndex = 5, Margin = new Padding(0, 12, 0, 0) };
        edit = ButtonFor(actions, L.T("Düze&nle…", "Ed&it…"), () => Edit(false));
        add = ButtonFor(actions, L.T("&Kayıt ekle…", "A&dd entry…"), () => Edit(true));
        remove = ButtonFor(actions, L.T("&Sil…", "De&lete…"), Remove);
        up = ButtonFor(actions, L.T("Yuka&rı taşı", "Move &up"), () => MoveRow(-1));
        down = ButtonFor(actions, L.T("Aşa&ğı taşı", "Move dow&n"), () => MoveRow(1));
        layout.Controls.Add(actions, 0, 3);
        layout.SetColumnSpan(actions, 2);
        status.Margin = new Padding(0, 10, 0, 0);
        layout.Controls.Add(status, 0, 4);
        layout.SetColumnSpan(status, 2);
        Controls.Add(layout);
        Controls.Add(menu);
        // Section names carry their entry count, so a screen reader user hears "Work experience, 3 entries".
        sections.FormattingEnabled = true;
        sections.Format += delegate(object s, ListControlConvertEventArgs e) { e.Value = SectionText((Section)e.ListItem); };
        sections.Items.AddRange(Model.Sections);
        sections.SelectedIndexChanged += delegate { if (!rendering) RenderRows(0); };
        entries.SelectedIndexChanged += delegate { if (!rendering) SetButtons(); };
        // The same rule in every section: Enter goes one step in, Esc one step back.
        // Section list -> form, or entry list -> form of the entry or of a new one.
        sections.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            if (entries.Enabled) entries.Focus();
            else Edit(false);
        };
        entries.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Edit(false); }
            else if (e.KeyData == Keys.Escape) { e.SuppressKeyPress = true; sections.Focus(); }
            else if (e.KeyData == Keys.Delete) { e.SuppressKeyPress = true; Remove(); } };
        // Insert adds an entry from either list; Delete removes the selected one (above).
        KeyEventHandler insert = delegate(object s, KeyEventArgs e)
        {
            if (e.KeyData != Keys.Insert || !add.Enabled) return;
            e.SuppressKeyPress = true;
            Edit(true);
        };
        sections.KeyDown += insert;
        entries.KeyDown += insert;
        entries.DoubleClick += delegate { Edit(false); };
        drafts.SelectedIndexChanged += delegate {
            if (rendering || drafts.SelectedIndex < 0) return;
            int previous = active;
            active = drafts.SelectedIndex;
            if (!Save()) { active = previous; RenderDrafts(); }
            RenderRows(0);
        };
        Shown += delegate { sections.Focus(); };
        try { ApplyShortcuts(Shortcuts.Load(ShortcutsPath, commands)); }
        catch (Exception)
        {
            Shown += delegate { Alert(L.T("Kısayollar okunamadı. Varsayılan kısayollar kullanılıyor.",
                "Shortcuts could not be read. Default shortcuts are in use.")); };
        }
        LoadLibrary();
        try { ApplyPreferences(Preferences.Load(PreferencesPath)); }
        catch (Exception error)
        {
            ApplyPreferences(new Preferences());
            Shown += delegate { Alert(L.T("Ayarlar okunamadı. Windows varsayılanları kullanılıyor. ", "Settings could not be read. Windows defaults are in use. ") + error.Message); };
        }
    }

    private void LoadLibrary()
    {
        try
        {
            if (File.Exists(Library))
            {
                int selected;
                var loaded = Model.ReadDrafts(Model.Read(Library), out selected);
                documents = loaded;
                active = selected;
            }
        }
        catch (Exception error)
        {
            loadFailed = true;
            Shown += delegate { RecoverLibrary(error); };
        }
        if (documents.Count == 0)
        {
            documents.Add(new Data { { "name", L.T("İlk taslak", "First draft") }, { "data", Model.NewCv() } });
            if (!loadFailed)
                Shown += delegate
                {
                    SetStatus(L.T("Hoş geldiniz. İlk öz geçmişinize başlamak için Enter’a basın; kişisel bilgiler formu açılır. F5 nerede olduğunuzu söyler, F1 kullanım kılavuzunu açar.",
                        "Welcome. Press Enter to start your first CV; the personal information form opens. F5 tells you where you are and F1 opens the user guide."));
                };
        }
        RenderDrafts();
        sections.SelectedIndex = 0;
        ShowStatus(loadFailed ? L.T("Yerel kayıt devre dışı.", "Local saving is disabled.") : L.T("Kılavuz ve kısayollar Yardım menüsünde.", "Find the guide and shortcuts in the Help menu."));
    }

    /// <param name="message">The result to announce; without it only the status bar changes.</param>
    private bool Save(string message = null)
    {
        try
        {
            if (loadFailed) throw new InvalidOperationException(L.T("Mevcut taslak dosyası okunamadığı için yerel kayıt devre dışı.", "Local saving is disabled because the existing draft file could not be read."));
            Directory.CreateDirectory(directory);
            // The previous library stays in taslaklar.json.bak so a damaged file can be recovered.
            Model.Write(Library, new Data { { "active", active }, { "drafts", documents } }, LibraryBackup);
            if (message == null) ShowStatus(L.T("Taslak kaydedildi.", "Draft saved."));
            else SetStatus(message, true);
            return true;
        }
        catch (Exception error)
        {
            ShowStatus(L.T("Taslak kaydedilemedi.", "The draft could not be saved."));
            Alert(L.T("Taslak kaydedilemedi. ", "The draft could not be saved. ") + error.Message);
            return false;
        }
    }

    private void RecoverLibrary(Exception error)
    {
        List<Data> restored = null;
        int restoredActive = 0;
        try
        {
            if (File.Exists(LibraryBackup)) restored = Model.ReadDrafts(Model.Read(LibraryBackup), out restoredActive);
        }
        catch (Exception) { restored = null; }

        string question = L.T("Yerel taslak dosyası okunamadı. ", "Local drafts could not be read. ") + error.Message +
            Environment.NewLine + Environment.NewLine +
            (restored != null
                ? string.Format(L.T("Son sağlam yedekte {0} taslak bulundu. Bozuk dosya ayrı bir adla saklansın ve yedek geri yüklensin mi?",
                    "The last good backup contains {0} drafts. Keep the damaged file under another name and restore the backup?"), restored.Count)
                : L.T("Bozuk dosya ayrı bir adla saklansın ve boş bir taslakla devam edilsin mi?",
                    "Keep the damaged file under another name and continue with an empty draft?")) +
            Environment.NewLine + Environment.NewLine +
            L.T("Hayır derseniz bu oturumda yerel kayıt devre dışı kalır. JSON yedeği yine alınabilir.",
                "If you choose No, local saving stays disabled in this session. You can still export a JSON backup.");
        if (MessageBox.Show(this, question, L.T("Öz Geçmiş Asistanı", "CV Assistant"), MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;

        string damaged = Path.Combine(directory, "taslaklar-bozuk-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".json");
        try { File.Move(Library, damaged); }
        catch (Exception moveError)
        {
            Alert(L.T("Bozuk dosya taşınamadı. Yerel kayıt devre dışı kalıyor. ", "The damaged file could not be moved. Local saving stays disabled. ") + moveError.Message);
            return;
        }
        loadFailed = false;
        if (restored != null)
        {
            documents = restored;
            active = restoredActive;
        }
        Save(restored != null
            ? L.T("Taslaklar yedekten geri yüklendi.", "Drafts were restored from the backup.")
            : L.T("Yeni bir taslak kütüphanesi başlatıldı.", "A new draft library was started."));
        RenderDrafts();
        RenderRows(0);
        sections.Focus();
    }

    private bool Filled(Section section)
    {
        return section.Key == "form" ? !Model.IsBlank(section, (Data)Cv["form"]) : ((List<Data>)Cv[section.Key]).Count > 0;
    }

    /// <summary>How far the CV has come, so nobody has to walk through the list to find out.</summary>
    private string Progress()
    {
        var empty = Model.Sections.Where(section => !Filled(section)).Select(section => section.Name).ToArray();
        return string.Format(L.T("Doldurulan bölüm: {0} / {1}.", "Sections filled in: {0} / {1}."), Model.Sections.Length - empty.Length, Model.Sections.Length) +
            (empty.Length == 0 ? "" : " " + L.T("Boş bölümler: ", "Empty sections: ") + string.Join(", ", empty) + ".");
    }

    private string SectionText(Section section)
    {
        if (documents.Count == 0) return section.Name;
        if (section.Key == "form") return section.Name + (Filled(section) ? "" : L.T(", henüz boş", ", still empty"));
        int count = ((List<Data>)Cv[section.Key]).Count;
        return section.Name + ", " + (count == 0 ? L.T("kayıt yok", "no entries") :
            string.Format(L.T("{0} kayıt", count == 1 ? "{0} entry" : "{0} entries"), count));
    }

    /// <summary>Updates only the section names whose entry count changed, keeping the selection.</summary>
    private void RefreshSectionNames()
    {
        bool wasRendering = rendering;
        rendering = true;
        int selected = sections.SelectedIndex;
        for (int i = 0; i < sections.Items.Count; i++)
        {
            string text = SectionText((Section)sections.Items[i]);
            if (sectionTexts[i] == text) continue;
            sectionTexts[i] = text;
            sections.Items[i] = sections.Items[i];
        }
        if (sections.SelectedIndex != selected) sections.SelectedIndex = selected;
        rendering = wasRendering;
    }

    private void RenderDrafts()
    {
        rendering = true;
        drafts.Items.Clear();
        drafts.Items.AddRange(documents.Select(d => Model.Value(d, "name")).ToArray());
        drafts.SelectedIndex = active;
        rendering = false;
    }

    private void RenderRows(int selected)
    {
        rendering = true;
        RefreshSectionNames();
        sectionTitle.Text = Current.Name;
        entries.AccessibleName = string.Format(L.T("{0} kayıtları", "{0} entries"), Current.Name);
        entries.Items.Clear();
        if (Current.Key != "form")
        {
            for (int i = 0; i < Rows.Count; i++) entries.Items.Add(Model.EntryName(Current, Rows[i], i));
            if (Rows.Count > 0)
            {
                entries.Items.Add(L.T("Yeni kayıt ekle…", "Add a new entry…"));
                entries.SelectedIndex = Math.Max(0, Math.Min(selected, Rows.Count - 1));
            }
        }
        rendering = false;
        SetButtons();
    }

    private void SetButtons()
    {
        int index = SelectedRow;
        bool repeated = Current.Key != "form";
        int count = repeated ? Rows.Count : 0;
        sectionHint.Text = !repeated
            ? L.T("Bu bölümdeki alanları açmak için Enter’a basın.", "Press Enter to open the fields in this section.")
            : count == 0
                ? L.T("Bu bölümde henüz kayıt yok. İlk kaydı eklemek için Enter’a basın.", "This section has no entries yet. Press Enter to add the first one.")
                : string.Format(L.T("{0} kayıt. Kayıtlara geçmek için Enter’a basın; yeni kayıt satırı listenin sonundadır.",
                    (count == 1 ? "{0} entry." : "{0} entries.") + " Press Enter to go to the list; the row for a new entry is at the end."), count);
        entries.Visible = count > 0;
        entries.TabStop = entries.Visible;
        entries.Enabled = entries.TabStop;
        // The hint label cannot take focus, so it is also read with the section list and the next button.
        sections.AccessibleDescription = sectionHint.Text;
        add.AccessibleDescription = repeated && count == 0 ? sectionHint.Text : null;
        edit.AccessibleDescription = repeated ? null : sectionHint.Text;
        add.Enabled = repeated;
        edit.Enabled = !repeated || index >= 0;
        remove.Enabled = index >= 0;
        up.Enabled = index > 0;
        down.Enabled = index >= 0 && index + 1 < count;
    }

    private void Edit(bool create, string initialField = null)
    {
        Section section = Current;
        bool personal = section.Key == "form";
        int index = SelectedRow;
        // Without a selected entry (an empty section or the last row of the list) this opens the form for a new one.
        if (!personal && !create && index < 0) create = true;
        Data original = personal ? (Data)Cv["form"] : create ? new Data { { "id", Guid.NewGuid().ToString("N") } } : Rows[index];
        var changed = new Data(original);
        string formTitle = personal ? section.Name :
            section.Name + ": " + (create ? L.T("yeni kayıt", "new entry") : Model.EntryName(section, original, index));
        using (var dialog = new FieldDialog(formTitle, initialField) { Font = Font })
        {
            foreach (var field in section.Fields)
            {
                if (Model.IsFlag(field)) dialog.Flag(field[0], L.Field(field[1]), Model.Checked(original, field[0]), FieldHint(field[0]));
                else dialog.Input(field[0], L.Field(field[1]), Model.Value(original, field[0]), field[1].EndsWith("*"), false, FieldHint(field[0]));
            }
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            dialog.CopyTo(changed);
        }
        if (create && Model.IsBlank(section, changed))
        {
            SetStatus(L.T("Form boş olduğu için kayıt eklenmedi.", "The form was empty, so no entry was added."), true);
            return;
        }
        if (personal) Cv["form"] = changed;
        else if (create) { Rows.Add(changed); index = Rows.Count - 1; }
        else Rows[index] = changed;
        Save(create ? string.Format(L.T("Eklendi: {0}. {1} bölümünde {2} kayıt var.", "Added: {0}. Entries in {1}: {2}."),
            Model.EntryTitle(section, changed), section.Name, Rows.Count) : L.T("Değişiklikler kaydedildi.", "Changes saved."));
        RenderRows(index);
        if (!personal) entries.Focus();
    }

    /// <summary>Help read by screen readers with a field: expected formats and what a check box changes.</summary>
    private static string FieldHint(string key)
    {
        switch (key)
        {
            case "startDate":
            case "endDate":
            case "date":
                return L.T("Örnek: 03/2024 veya yalnızca yıl, 2024.", "Example: 03/2024, or only the year, 2024.");
            case "current":
                return L.T("İşaretlenirse çıktıda bitiş tarihi yerine “Halen” yazılır.", "When checked, exports show “Present” instead of an end date.");
            case "hideSensitive":
                return L.T("Bilgiler taslakta kalır, yalnızca önizleme ve dışa aktarmada gösterilmez. Uluslararası başvurularda önerilir.",
                    "The details stay in the draft and are only left out of the preview and exports. Recommended for international applications.");
            case "description":
            case "summary":
            case "skills":
                return L.T("Madde işaretli liste için satırı tire ve boşlukla başlatın.", "Start a line with a hyphen and a space for a bulleted list.");
            case "linkedin":
            case "website":
            case "link":
                return L.T("https:// ile başlayan tam adres.", "A full address starting with https://.");
            default:
                return null;
        }
    }

    private void Remove()
    {
        int index = SelectedRow;
        if (index < 0 || MessageBox.Show(this, entries.Text + L.T(" silinsin mi?", " — delete this entry?"), L.T("Kaydı sil", "Delete entry"), MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        Data removed = Rows[index];
        Rows.RemoveAt(index);
        if (Save(L.T("Kayıt silindi. Geri almak için Ctrl+Z.", "Entry deleted. Press Ctrl+Z to undo.")))
            lastDeletion[Cv] = new DeletedRecord(Current, index, removed);
        else Rows.Insert(index, removed);
        RenderRows(index);
        if (entries.Enabled) entries.Focus(); else add.Focus();
    }

    private void DuplicateEntry()
    {
        int index = SelectedRow;
        if (Current.Key == "form" || index < 0)
        {
            SetStatus(L.T("Çoğaltmak için önce bir bölümdeki kaydı seçin.", "Select an entry in a section first."), true);
            return;
        }
        var copy = Model.CopyCv(new Data { { "form", new Data() }, { Current.Key, new List<Data> { Rows[index] } } });
        var row = ((List<Data>)copy[Current.Key])[0];
        row["id"] = Guid.NewGuid().ToString("N");
        Rows.Insert(index + 1, row);
        if (!Save(L.T("Kayıt çoğaltıldı. Kopya seçili; düzenlemek için Enter.", "Entry duplicated. The copy is selected; press Enter to edit it.")))
        {
            Rows.RemoveAt(index + 1);
            return;
        }
        RenderRows(index + 1);
        entries.Focus();
    }

    /// <summary>Speaks where the user is: draft, section, entry and output language.</summary>
    private void WhereAmI()
    {
        string where = string.Format(L.T("Taslak: {0}. Bölüm: {1}.", "Draft: {0}. Section: {1}."), drafts.Text, SectionText(Current));
        if (SelectedRow >= 0)
            where += " " + string.Format(L.T("Seçili kayıt: {0}, toplam {1}.", "Selected entry: {0} of {1}."), entries.Text, Rows.Count);
        where += " " + string.Format(L.T("CV çıktı dili: {0}.", "CV output language: {0}."), OutputLanguage == "en" ? "English" : "Türkçe") + " " + Progress();
        // Also shown in the status bar: Windows accepts announcements even when no screen reader is running.
        // F6 still opens the last operation.
        status.Text = where;
        if (!Speech.Announce(ActiveControl ?? (Control)this, where, true))
            ReadText(L.T("Neredeyim?", "Where am I?"), where);
    }

    private void UndoDelete()
    {
        DeletedRecord deleted;
        if (!lastDeletion.TryGetValue(Cv, out deleted))
        {
            SetStatus(L.T("Bu taslakta geri alınacak silme işlemi yok.", "This draft has no deletion to undo."), true);
            return;
        }

        var rows = (List<Data>)Cv[deleted.Section.Key];
        int index = Math.Min(deleted.Index, rows.Count);
        rows.Insert(index, deleted.Record);
        if (!Save(L.T("Silinen kayıt geri alındı.", "Deleted entry restored.")))
        {
            rows.RemoveAt(index);
            return;
        }

        lastDeletion.Remove(Cv);
        sections.SelectedItem = deleted.Section;
        RenderRows(index);
        entries.Focus();
    }

    private void MoveRow(int direction)
    {
        int index = SelectedRow, next = index + direction;
        if (index < 0 || next < 0 || next >= Rows.Count) return;
        Data item = Rows[index];
        Rows[index] = Rows[next];
        Rows[next] = item;
        if (!Save())
        {
            Rows[next] = Rows[index];
            Rows[index] = item;
            next = index;
        }
        else SetStatus(string.Format(L.T("Kayıt {0}. sıraya taşındı.", "Entry moved to position {0}."), next + 1));
        RenderRows(next);
        entries.Focus();
    }

    private string AskName(string title, string initial)
    {
        using (var dialog = new FieldDialog(title) { Font = Font })
        {
            dialog.Input("name", L.T("&Taslak adı", "&Draft name"), initial, false);
            while (dialog.ShowDialog(this) == DialogResult.OK)
            {
                var values = new Data();
                dialog.CopyTo(values);
                string name = Model.Value(values, "name").Trim();
                if (name.Length > 0) return name;
                Alert(L.T("Taslak adı boş olamaz. Bir ad yazın.", "The draft name cannot be empty. Enter a name."));
            }
            return null;
        }
    }

    private void NewDraft()
    {
        string name = AskName(L.T("Yeni taslak", "New draft"), L.T("Taslak ", "Draft ") + (documents.Count + 1));
        if (!string.IsNullOrEmpty(name)) AddDraft(name, Model.NewCv());
    }

    private void DuplicateDraft()
    {
        string name = AskName(L.T("Etkin taslağı çoğalt", "Duplicate active draft"), drafts.Text + L.T(" kopyası", " copy"));
        if (string.IsNullOrEmpty(name)) return;
        string language = Model.Value(documents[active], "outputLanguage");
        try { AddDraft(name, Model.CopyCv(Cv), L.T("Taslak çoğaltıldı ve etkinleştirildi.", "Draft duplicated and activated."), language.Length > 0 ? language : null); }
        catch (Exception error) { Alert(L.T("Taslak çoğaltılamadı. ", "The draft could not be duplicated. ") + error.Message); }
    }

    private void AddDraft(string name, Data cv, string message = null, string outputLanguage = null)
    {
        var draft = new Data { { "name", name }, { "data", cv } };
        if (outputLanguage != null) draft["outputLanguage"] = outputLanguage;
        AddDrafts(new List<Data> { draft }, message);
    }

    private void AddDrafts(List<Data> added, string message)
    {
        int previous = active, firstAdded = documents.Count;
        foreach (var draft in added)
        {
            if (Model.Value(draft, "name").Trim().Length == 0) draft["name"] = L.T("Taslak ", "Draft ") + (documents.Count + 1);
            documents.Add(draft);
        }
        active = firstAdded;
        if (!Save(message) && !loadFailed)
        {
            documents.RemoveRange(firstAdded, documents.Count - firstAdded);
            active = previous;
        }
        RenderDrafts();
        RenderRows(0);
        sections.Focus();
    }

    private void DeleteDraft()
    {
        string title = L.T("Etkin taslağı sil", "Delete active draft");
        if (documents.Count < 2)
        {
            MessageBox.Show(this, L.T("Son taslak silinemez. Önce yeni bir taslak oluşturun.", "The last draft cannot be deleted. Create another draft first."),
                title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        string name = drafts.Text;
        if (MessageBox.Show(this, string.Format(L.T("“{0}” taslağı silinsin mi? Bu işlem geri alınamaz. Gerekirse önce JSON yedeği alın.",
                "Delete the draft “{0}”? This cannot be undone. Back it up as JSON first if you may need it."), name),
            title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

        int previous = active;
        Data removed = documents[active];
        documents.RemoveAt(active);
        active = Math.Min(previous, documents.Count - 1);
        if (Save(string.Format(L.T("“{0}” taslağı silindi.", "The draft “{0}” was deleted."), name)))
            lastDeletion.Remove((Data)removed["data"]);
        else
        {
            documents.Insert(previous, removed);
            active = previous;
        }
        RenderDrafts();
        RenderRows(0);
        drafts.Focus();
    }

    private void ChooseOutputLanguage()
    {
        string title = L.T("CV çıktı dili", "CV output language");
        using (var dialog = new FieldDialog(title, "language") { Font = Font })
        {
            dialog.Note(L.T("Önizleme, düz metin, Word ve PDF çıktılarındaki başlıklar ve yapay zekâ özeti bu dilde hazırlanır. Yazdığınız metin çevrilmez. Arayüz dili değişmez.",
                "Headings in the preview, plain text, Word and PDF exports, and AI summaries use this language. Your own text is not translated. The interface language does not change."));
            dialog.Choice("language", L.T("Çıktı &dili", "Output &language"), new[] { "Türkçe", "English" }, OutputLanguage == "en" ? 1 : 0);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var values = new Data();
            dialog.CopyTo(values);
            string selected = Model.Value(values, "language") == "English" ? "en" : "tr";
            object previous;
            bool hadLanguage = documents[active].TryGetValue("outputLanguage", out previous);
            documents[active]["outputLanguage"] = selected;
            if (!Save(string.Format(L.T("Bu taslağın çıktı dili: {0}.", "Output language for this draft: {0}."), selected == "en" ? "English" : "Türkçe")))
            {
                if (hadLanguage) documents[active]["outputLanguage"] = previous;
                else documents[active].Remove("outputLanguage");
            }
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (NativeMethods.ShowExisting != 0 && m.Msg == NativeMethods.ShowExisting)
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            NativeMethods.Activate(Handle);
            return;
        }
        base.WndProc(ref m);
    }

    private void Rename()
    {
        string name = AskName(L.T("Taslağı yeniden adlandır", "Rename draft"), drafts.Text);
        if (string.IsNullOrEmpty(name)) return;
        string previous = drafts.Text;
        documents[active]["name"] = name;
        if (!Save()) documents[active]["name"] = previous;
        else SetStatus(string.Format(L.T("Taslağın adı “{0}” oldu.", "The draft is now named “{0}”."), name));
        RenderDrafts();
    }

    private void Import()
    {
        using (var dialog = new OpenFileDialog {
            Title = L.T("JSON yedeğini veya taslak arşivini aç", "Open JSON backup or draft archive"),
            Filter = L.T("JSON yedeği veya taslak arşivi (*.json)|*.json", "JSON backup or draft archive (*.json)|*.json")
        })
        {
            // Reinstalling archives old drafts as taslaklar-onceki-*.json; start where they are.
            try
            {
                if (Directory.Exists(directory) && Directory.GetFiles(directory, "taslaklar-onceki-*.json").Length > 0)
                    dialog.InitialDirectory = directory;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                object content = Model.Read(dialog.FileName);
                if (Model.IsLibrary(content))
                {
                    int ignored;
                    var imported = Model.ReadDrafts(content, out ignored);
                    AddDrafts(imported, string.Format(L.T("{0} taslak içe aktarıldı. İlki etkinleştirildi.", "{0} drafts imported. The first one is active."), imported.Count));
                }
                else AddDraft(Path.GetFileNameWithoutExtension(dialog.FileName), Model.Normalize(content));
            }
            catch (Exception error) { Alert(L.T("Yedek içe aktarılamadı. ", "The backup could not be imported. ") + error.Message); }
        }
    }

    private enum ExportFormat { Json, Text, Word, Pdf }

    private void Export(ExportFormat format)
    {
        using (var dialog = new SaveFileDialog {
            Title = format == ExportFormat.Json ? L.T("JSON yedeğini kaydet", "Save JSON backup") : format == ExportFormat.Word ? L.T("Word belgesini kaydet", "Save Word document") : format == ExportFormat.Pdf ? L.T("PDF dosyasını kaydet", "Save PDF file") : L.T("Düz metin olarak kaydet", "Save as plain text"),
            Filter = format == ExportFormat.Json ? L.T("JSON yedeği (*.json)|*.json", "JSON backup (*.json)|*.json") : format == ExportFormat.Word ? L.T("Word belgesi (*.docx)|*.docx", "Word document (*.docx)|*.docx") : format == ExportFormat.Pdf ? L.T("PDF dosyası (*.pdf)|*.pdf", "PDF file (*.pdf)|*.pdf") : L.T("Düz metin (*.txt)|*.txt", "Plain text (*.txt)|*.txt"),
            FileName = ExportFileName()
        })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string exportTitle = L.T("Dışa aktarma", "Export");
            try
            {
                using (L.Use(OutputLanguage))
                {
                    if (format == ExportFormat.Json)
                    {
                        var payload = new Data(Cv) { { "app", "ozgecmis-asistani" }, { "exportedAt", DateTime.UtcNow.ToString("o") } };
                        Model.Write(dialog.FileName, payload);
                    }
                    else if (format == ExportFormat.Word) WordExport.Save(dialog.FileName, Cv);
                    else if (format == ExportFormat.Pdf) PdfExport.Save(dialog.FileName, Cv);
                    else Model.AtomicWrite(dialog.FileName, Model.Plain(Cv));
                }
            }
            catch (Exception error)
            {
                Alert(L.T("Dosya kaydedilemedi. ", "The file could not be saved. ") + error.Message);
                return;
            }
            string saved = (format == ExportFormat.Json ? L.T("Yedeğiniz hazır: ", "Your backup is ready: ") : L.T("Öz geçmişiniz hazır: ", "Your CV is ready: ")) +
                Path.GetFileName(dialog.FileName);
            if (format == ExportFormat.Json)
            {
                SetStatus(saved, true);
                return;
            }
            ShowStatus(saved);
            int findings = CvReview.Findings(Cv).Count();
            if (findings > 0)
                saved += Environment.NewLine + string.Format(L.T("CV denetimi göz atmanızı önerdiği {0} nokta buldu; F7 ile açabilirsiniz.",
                    findings == 1 ? "The CV review suggests checking {0} thing; press F7 to open it." : "The CV review suggests checking {0} things; press F7 to open it."), findings);
            if (MessageBox.Show(this, saved + Environment.NewLine + L.T("Şimdi açılsın mı?", "Open it now?"), exportTitle,
                MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try { Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true }); }
            catch (Exception error) { Alert(L.T("Dosya açılamadı. ", "The file could not be opened. ") + error.Message); }
        }
    }

    private string ExportFileName()
    {
        string name = Model.Value((Data)Cv["form"], "name").Trim();
        if (name.Length == 0) return L.T("ozgecmis", "cv");
        foreach (char invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
        return name.Length > 80 ? name.Substring(0, 80) : name;
    }

    private void Preview()
    {
        string text;
        using (L.Use(OutputLanguage)) text = Model.Plain(Cv);
        ReadText(L.T("Düz metin önizlemesi", "Plain text preview"), text, true);
    }

    private void FindInCv()
    {
        string query = "";
        int selected = -1;
        while (true)
        {
            FieldReference target;
            using (var dialog = new SearchDialog(Cv, query, selected) { Font = Font })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedField == null) return;
                target = dialog.SelectedField;
                query = dialog.Query;
                selected = dialog.SelectedIndex;
            }
            GoToField(target);
        }
    }

    private void GoToField(FieldReference target)
    {
        sections.SelectedItem = target.Section;
        if (target.Section.Key != "form") entries.SelectedIndex = target.Row;
        Edit(false, target.Field);
    }

    private void Review()
    {
        Control origin = ActiveControl;
        var container = origin as ContainerControl;
        while (container != null && container.ActiveControl != null)
        {
            origin = container.ActiveControl;
            container = origin as ContainerControl;
        }
        int selected = 0;
        while (true)
        {
            FieldReference target;
            using (var dialog = new ReviewDialog(CvReview.Findings(Cv).ToArray(), selected) { Font = Font })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedFinding == null) break;
                target = dialog.SelectedFinding;
                selected = dialog.SelectedIndex;
            }
            GoToField(target);
        }
        if (origin == null || !origin.Focus()) sections.Focus();
    }

    private void CompareJobPosting()
    {
        string title = L.T("İş ilanı karşılaştırması", "Job posting comparison");
        using (var dialog = new FieldDialog(title, "posting", L.T("&Karşılaştır", "&Compare")) { Font = Font })
        {
            dialog.Note(L.T("İlan metnini yapıştırın. Karşılaştırma bu bilgisayarda yapılır ve ilan kaydedilmez.",
                "Paste the posting. The comparison runs on this computer and the posting is not saved."));
            dialog.Input("posting", L.T("İlan &metni", "Posting &text"), "", true);
            while (dialog.ShowDialog(this) == DialogResult.OK)
            {
                var values = new Data();
                dialog.CopyTo(values);
                string posting = Model.Value(values, "posting");
                if (posting.Length > 30000)
                {
                    Alert(L.T("En fazla 30.000 karakterlik bir ilan metni girin.",
                        "Enter no more than 30,000 characters of posting text."));
                    continue;
                }

                string report = JobMatch.Report(Cv, posting);
                if (report != null)
                {
                    ReadText(title, report, true);
                    return;
                }
                Alert(L.T("Karşılaştırılacak terim bulunamadı. İlan metnini yapıştırın ve yeniden deneyin.",
                    "No terms were found to compare. Paste the posting and try again."));
            }
        }
    }

    private void SuggestSummary()
    {
        string suggested = SummaryDialog.Suggest(this, Cv, ApiKeysPath, OutputLanguage);
        if (suggested == null) return;
        var form = (Data)Cv["form"];
        object previous;
        bool hadSummary = form.TryGetValue("summary", out previous);
        form["summary"] = suggested;
        if (!Save(L.T("Profesyonel özet kaydedildi.", "Professional summary saved.")))
        {
            if (hadSummary) form["summary"] = previous;
            else form.Remove("summary");
        }
    }

    private void OpenPreferences()
    {
        using (var dialog = new PreferencesDialog(preferences, ApiKeysPath) { Font = Font })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var selected = dialog.SelectedPreferences();
                selected.Save(PreferencesPath);
                ApplyPreferences(selected);
                if (selected.Language != L.Language)
                {
                    MessageBox.Show(this,
                        L.T("Dil değişikliğini uygulamak için programı kapatıp yeniden açın.",
                            "Close and reopen the app to apply the language change."),
                        L.T("Ayarlar", "Settings"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                SetStatus(L.T("Ayarlar kaydedildi.", "Settings saved."), true);
            }
            catch (Exception error) { Alert(L.T("Ayarlar kaydedilemedi. ", "Settings could not be saved. ") + error.Message); }
        }
    }

    private void ApplyPreferences(Preferences selected)
    {
        Font previous = customFont;
        customFont = selected.CreateFont();
        Font = customFont ?? SystemFonts.MessageBoxFont;
        var previousHeading = headingFont;
        headingFont = new Font(Font, Font.Style | FontStyle.Bold);
        sectionsCaption.Font = sectionTitle.Font = headingFont;
        // Menus keep the Windows menu font unless told otherwise, so they would ignore the text size setting.
        MainMenuStrip.Font = Font;
        if (Visible) Ui.Fit(this);
        if (previousHeading != null) previousHeading.Dispose();
        if (previous != null) previous.Dispose();
        preferences = selected;
        // Status messages are spoken with UIA notifications (see SetStatus), which screen readers announce
        // wherever the focus is. A live region on the label as well would make them speak twice.
        Speech.Enabled = selected.Announce;
    }

    /// <summary>Shows the message in the status bar only, e.g. when a message box with the same text follows.</summary>
    private void ShowStatus(string message)
    {
        status.Text = lastOperation = message;
        announceTimer.Stop();
        pendingMessage = null;
    }

    /// <summary>
    /// Shows the message in the status bar and speaks it. Speaking waits a moment, until the dialog has closed and
    /// the focus has moved, because screen readers stop talking when the focus changes.
    /// </summary>
    /// <param name="confirm">With announcements off, show the message in a box. Leave false for minor results.</param>
    private void SetStatus(string message, bool confirm = false)
    {
        ShowStatus(message);
        pendingMessage = message;
        pendingConfirm = confirm;
        announceTimer.Start();
    }

    private void SpeakPending()
    {
        announceTimer.Stop();
        string message = pendingMessage;
        pendingMessage = null;
        if (message == null || IsDisposed) return;
        Form front = Ui.Front(this);
        if (!Speech.Announce(front.ActiveControl ?? front, message) && pendingConfirm)
            MessageBox.Show(front, message, AppInfo.Product, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>Adds a copy button. The result is spoken and also shown next to the buttons.</summary>
    private static void CopyButton(Control actions, Form dialog, Label result, string label, string content, string copied)
    {
        ButtonFor(actions, label, () =>
        {
            try { Clipboard.SetText(content, TextDataFormat.UnicodeText); }
            catch (ExternalException)
            {
                MessageBox.Show(dialog, L.T("Pano şu anda kullanılamıyor. Yeniden deneyin.", "The clipboard is busy. Try again."),
                    dialog.Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            result.Text = copied;
            if (!Speech.Announce(dialog.ActiveControl ?? dialog, copied))
                MessageBox.Show(dialog, copied, dialog.Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        });
    }

    private static Label CopyResult() { return new Label { AutoSize = true, Margin = new Padding(6, 9, 3, 3) }; }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) announceTimer.Dispose();
        if (disposing && headingFont != null)
        {
            headingFont.Dispose();
            headingFont = null;
        }
        if (disposing && customFont != null)
        {
            customFont.Dispose();
            customFont = null;
        }
    }

    private void Help()
    {
        try
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "kilavuz-" + L.Language + ".html");
            Model.AtomicWrite(path, HtmlGuide.Render(commands));
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception error)
        {
            Alert(L.T("HTML kılavuzu açılamadı. ", "The HTML guide could not be opened. ") + error.Message);
        }
    }

    private void About()
    {
        string title = string.Format(L.T("{0} hakkında", "About {0}"), AppInfo.Product);
        string content = AboutText();
        using (var dialog = new Form {
            Text = title, StartPosition = FormStartPosition.CenterParent, ClientSize = Ui.Scale(600, 400),
            MinimumSize = Ui.Scale(460, 320), AutoScaleMode = AutoScaleMode.Font, Font = Font,
            ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false
        })
        {
            var text = new TextBox {
                AccessibleName = title, Text = content, ReadOnly = true, Multiline = true,
                ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, TabIndex = 0
            };
            Ui.KeepOnScreen(dialog);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6), TabIndex = 1 };
            Action<string> open = target =>
            {
                try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
                catch (Exception error) { Alert(L.T("Bağlantı açılamadı. ", "The link could not be opened. ") + error.Message); }
            };
            ButtonFor(actions, L.T("&Web sayfası", "&Website"), () => open(ReleaseUpdates.Repository));
            ButtonFor(actions, L.T("&Sürüm notları", "Release &notes"), () => open(ReleaseUpdates.Repository + "/releases"));
            ButtonFor(actions, L.T("&Lisans", "&License"), () =>
            {
                string license = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LICENSE");
                open(File.Exists(license) ? license : ReleaseUpdates.Repository + "/blob/main/LICENSE");
            });
            var copyResult = CopyResult();
            CopyButton(actions, dialog, copyResult, L.T("Bilgileri k&opyala", "Co&py details"), content,
                L.T("Sürüm bilgileri panoya kopyalandı. Hata bildirirken yapıştırabilirsiniz.",
                    "Version details copied. You can paste them when reporting a problem."));
            var close = ButtonFor(actions, L.T("&Kapat", "&Close"), dialog.Close);
            actions.Controls.Add(copyResult);
            dialog.Controls.Add(text);
            dialog.Controls.Add(actions);
            dialog.CancelButton = close;
            dialog.ActiveControl = text;
            text.SelectionStart = 0;
            // Product, version and developer are spoken at once; system details stay in the text for arrow-key reading.
            int details = content.IndexOf(L.T("Sistem bilgileri", "System information"), StringComparison.Ordinal);
            dialog.Shown += delegate { Speech.Announce(text, details > 0 ? content.Substring(0, details) : content); };
            dialog.ShowDialog(this);
        }
    }

    private string AboutText()
    {
        string nl = Environment.NewLine;
        return AppInfo.Product + nl +
            string.Format(L.T("Sürüm {0}", "Version {0}"), AppInfo.DisplayVersion) + " · " +
                (AppPaths.Portable ? L.T("Taşınabilir paket", "Portable package") : L.T("Kurulumlu paket", "Installed package")) + nl +
            L.T("Görme engelli kullanıcılar için ekran okuyucu uyumlu öz geçmiş hazırlama programı.",
                "A screen reader friendly CV builder for blind and visually impaired users.") + nl + nl +
            L.T("Geliştirici: ", "Developer: ") + AppInfo.Publisher + nl +
            AppInfo.Copyright + ". " + L.T("MIT lisansı ile dağıtılır.", "Distributed under the MIT License.") + nl +
            L.T("Web sayfası: ", "Website: ") + ReleaseUpdates.Repository + nl + nl +
            L.T("Sistem bilgileri", "System information") + nl +
            "Windows " + Environment.OSVersion.Version + (Environment.Is64BitOperatingSystem ? L.T(", 64 bit", ", 64-bit") : L.T(", 32 bit", ", 32-bit")) + nl +
            ".NET Framework " + Environment.Version + nl +
            L.T("Veri klasörü: ", "Data folder: ") + directory + nl + nl +
            L.T("Üçüncü taraf bileşenler: PDFsharp 6.2.4 (MIT lisansı). Lisans metinleri program klasöründeki Licenses klasöründedir.",
                "Third-party components: PDFsharp 6.2.4 (MIT License). License texts are in the Licenses folder in the program folder.");
    }

    private void OpenFeedback()
    {
        string title = L.T("Geri bildirim", "Feedback");
        using (var dialog = new FieldDialog(title, "firstName", L.T("E-posta &taslağı aç", "Open email &draft")) { Font = Font })
        {
            dialog.Note(string.Format(L.T("Mesaj {0} adresine hazırlanır. Taslağı e-posta uygulamanızda inceleyip gönderebilirsiniz.",
                "Your message is addressed to {0}. Review and send the draft in your email application."), FeedbackMessage.Recipient));
            dialog.Input("firstName", L.T("&Ad", "&First name"), "", false);
            dialog.Input("lastName", L.T("&Soyad", "&Last name"), "", false);
            dialog.Input("problem", L.T("Sorun veya &öneri", "Issue or &suggestion"), "", true);
            while (dialog.ShowDialog(this) == DialogResult.OK)
            {
                var values = new Data();
                dialog.CopyTo(values);
                string firstName = Model.Value(values, "firstName");
                string lastName = Model.Value(values, "lastName");
                string problem = Model.Value(values, "problem");
                if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) || string.IsNullOrWhiteSpace(problem))
                {
                    Alert(L.T("Adınızı, soyadınızı ve sorun veya önerinizi yazın.",
                        "Enter your first name, last name and issue or suggestion."));
                    continue;
                }

                var feedback = new FeedbackMessage(firstName, lastName, problem);
                string uri = feedback.MailUri();
                if (uri != null)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
                        return;
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                }

                string note = uri == null ?
                    L.T("Mesaj uzun. Taslağı kopyalayıp e-posta uygulamanıza yapıştırabilirsiniz.",
                        "The message is long. Copy the draft and paste it into your email application.") :
                    L.T("E-posta uygulaması açılamadı. Taslağı kopyalayıp e-posta uygulamanıza yapıştırabilirsiniz.",
                        "The email application could not be opened. Copy the draft and paste it into your email application.");
                ReadText(title, feedback.CopyText(), true, note);
                return;
            }
        }
    }

    private async void CheckForUpdates()
    {
        if (checkingUpdates) return;
        checkingUpdates = true;
        string title = L.T("Güncellemeleri denetle", "Check for updates");
        SetStatus(L.T("GitHub sürümleri denetleniyor…", "Checking GitHub releases…"));
        try
        {
            var update = await ReleaseUpdates.Check();
            if (IsDisposed || Disposing) return;
            // When a message box follows, only the status bar changes: the box itself is read by the screen reader.
            if (update == null)
            {
                ShowStatus(string.Format(L.T("Öz Geçmiş Asistanı güncel. Kullandığınız sürüm: {0}.",
                    "CV Assistant is up to date. You are using version {0}."), AppInfo.DisplayVersion));
                MessageBox.Show(Ui.Front(this), status.Text, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ShowStatus(string.Format(L.T("{0} sürümü indirilebilir. Kullandığınız sürüm: {1}.", "Version {0} is available. You are using version {1}."),
                AppInfo.Display(update.Version), AppInfo.DisplayVersion));
            string question = status.Text + Environment.NewLine + Environment.NewLine +
                L.T("Dosyayı şimdi indirmek ister misiniz?", "Would you like to download the file now?");
            if (MessageBox.Show(Ui.Front(this), question, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;

            string saved;
            using (var save = new SaveFileDialog {
                Title = L.T("Güncelleme dosyasını kaydet", "Save update file"), FileName = update.Name,
                Filter = AppPaths.Portable ? L.T("Portable ZIP (*.zip)|*.zip", "Portable ZIP (*.zip)|*.zip") :
                    L.T("Kurulum dosyası (*.exe)|*.exe", "Setup file (*.exe)|*.exe")
            })
            {
                if (save.ShowDialog(Ui.Front(this)) != DialogResult.OK) return;
                SetStatus(L.T("Güncelleme indiriliyor. Bu birkaç saniye sürebilir.", "Downloading the update. This may take a few seconds."));
                await ReleaseUpdates.Download(update, save.FileName);
                saved = save.FileName;
            }
            if (IsDisposed || Disposing) return;
            ShowStatus(L.T("Dosya indirildi ve SHA-256 özeti doğrulandı.", "The file was downloaded and its SHA-256 digest was verified."));
            if (AppPaths.Portable)
            {
                MessageBox.Show(Ui.Front(this), status.Text + Environment.NewLine + Environment.NewLine +
                    L.T("Güncellemek için programı kapatın ve ZIP dosyasını bu klasöre çıkarın. Data klasörünü silmeyin.",
                        "To update, close the app and extract the ZIP file into this folder. Keep the Data folder."),
                    title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // The download runs in the background. If a form was opened meanwhile, closing the app would lose what is typed there.
            if (Ui.Front(this) != this)
            {
                MessageBox.Show(Ui.Front(this), status.Text + Environment.NewLine + Environment.NewLine +
                    string.Format(L.T("Kurulum için önce açık pencerede işinizi bitirin, sonra programı kapatıp şu dosyayı çalıştırın: {0}",
                        "To install it, finish your work in the open window, close the app and run this file: {0}"), saved),
                    title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // Installed edition: offer to start setup now; drafts are kept by the upgrade.
            if (MessageBox.Show(this, status.Text + Environment.NewLine + Environment.NewLine +
                    L.T("Kurulum şimdi başlatılsın mı? Öz Geçmiş Asistanı kapanır, taslaklarınız korunur.",
                        "Start setup now? CV Assistant will close. Your drafts are kept."),
                    title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;
            Process.Start(new ProcessStartInfo(saved) { UseShellExecute = true });
            Close();
        }
        catch (Exception error)
        {
            if (IsDisposed || Disposing) return;
            ShowStatus(L.T("Güncelleme işlemi tamamlanamadı.", "The update operation did not complete."));
            Alert(status.Text + " " + error.Message);
        }
        finally { checkingUpdates = false; }
    }

    private void ReadText(string title, string content, bool allowCopy = false, string note = null)
    {
        using (var dialog = new Form { Text = title, StartPosition = FormStartPosition.CenterParent, ClientSize = Ui.Scale(640, 450), AutoScaleMode = AutoScaleMode.Font, Font = Font,
            ShowInTaskbar = false, MinimizeBox = false })
        {
            var text = new TextBox { AccessibleName = title, AccessibleDescription = note, Text = content, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, TabIndex = 0 };
            var close = new Button { Text = L.T("&Kapat", "&Close"), DialogResult = DialogResult.Cancel, Dock = DockStyle.Bottom, TabIndex = 1, Height = 36 };
            Ui.KeepOnScreen(dialog);
            dialog.Controls.Add(text);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, TabIndex = 1 };
            var copyResult = CopyResult();
            if (allowCopy)
                CopyButton(actions, dialog, copyResult, L.T("Tüm metni k&opyala", "Co&py all text"), content,
                    L.T("Metin panoya kopyalandı.", "Text copied to the clipboard."));
            actions.Controls.Add(close);
            actions.Controls.Add(copyResult);
            close.Dock = DockStyle.None;
            close.AutoSize = true;
            dialog.Controls.Add(actions);
            if (note != null)
            {
                var label = new Label { Text = note, Dock = DockStyle.Top, Padding = new Padding(8) };
                // As tall as the wrapped text needs, also with large text.
                label.SizeChanged += delegate { label.Height = label.GetPreferredSize(new Size(label.Width, 0)).Height; };
                dialog.Controls.Add(label);
            }
            dialog.CancelButton = close;
            dialog.ActiveControl = text;
            text.SelectionStart = 0;
            // Short texts (status, About) are read in full at once; longer ones are read from the top on request.
            dialog.Shown += delegate
            {
                Speech.Announce(text, content.Length <= 600 ? content :
                    L.T("Metni okumak için ok tuşlarını veya ekran okuyucunuzun tümünü oku komutunu kullanın.",
                        "Use the arrow keys or your screen reader's say all command to read the text."));
            };
            dialog.ShowDialog(this);
        }
    }

    private void Alert(string message)
    {
        MessageBox.Show(Ui.Front(this), message, L.T("Öz Geçmiş Asistanı", "CV Assistant"), MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private static Button ButtonFor(Control parent, string text, Action action)
    {
        var button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(0, 32) };
        button.Click += delegate { action(); };
        parent.Controls.Add(button);
        return button;
    }

    private void OpenShortcuts()
    {
        using (var dialog = new ShortcutsDialog(commands) { Font = Font })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Shortcuts.Save(ShortcutsPath, dialog.Assignments);
                ApplyShortcuts(dialog.Assignments);
                SetStatus(L.T("Kısayollar kaydedildi.", "Shortcuts saved."), true);
            }
            catch (Exception error)
            {
                Alert(L.T("Kısayollar kaydedilemedi. ", "Shortcuts could not be saved. ") + error.Message);
            }
        }
    }

    private void ApplyShortcuts(Dictionary<string, Keys> assignments)
    {
        foreach (var command in commands)
            command.Item.ShortcutKeys = assignments[command.Id];
    }

    private void Command(ToolStripMenuItem parent, string id, string text, Keys key, Action action)
    {
        var item = new ToolStripMenuItem(text) { ShortcutKeys = key };
        item.Click += delegate { action(); };
        parent.DropDownItems.Add(item);
        commands.Add(new ShortcutCommand(id, item, key));
    }
}
