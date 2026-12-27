using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Data = System.Collections.Generic.Dictionary<string, object>;

// Checks the accessibility, data-safety and 2026.12 features. Build with: .\Build.ps1 -TestSource AccessibilitySmoke.cs
internal static class ReleaseSmoke
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    private static volatile string step = "start";

    private static void Run(Action check)
    {
        step = check.Method.Name;
        check();
    }

    [STAThread]
    static void Main(string[] args)
    {
        string root = args[0];
        // An unexpected message box would otherwise block the run forever.
        var watchdog = new System.Threading.Thread(() =>
        {
            System.Threading.Thread.Sleep(60000);
            Console.Error.WriteLine("Timed out during " + step + ".");
            Environment.Exit(3);
        }) { IsBackground = true };
        watchdog.Start();
        Application.EnableVisualStyles();
        Run(CheckAccessibilityImprovements);
        foreach (string language in new[] { "tr", "en" })
            using (L.Use(language))
                CheckAccessKeys(language);
        Run(CheckShortcutRules);
        CheckDraftArchiveImport(root);
        CheckOutputs(root);
        Run(CheckSectionCountsAndBackup);
        Run(CheckUnsavedChanges);
        CheckContentFeatures(root);
        Run(CheckAnnouncements);
        Run(CheckProductInfo);
        Run(CheckPrompts);
        Run(CheckVisibleResults);
        Run(() => CheckUpgradeAndDates(root));
        Run(CheckFirstCv);
        Run(CheckScreenSupport);
        Console.WriteLine("Accessibility switches, unique access keys, shortcut rules, archive import, entry headings, output language, section counts, library backup, unsaved-change detection, bullets, ongoing and hidden fields, review findings, spoken notifications, dialog notes, guide and product details, close prompts, visible results, kept shortcuts, date formats and screen scaling passed.");
    }

    private static void CheckContentFeatures(string root)
    {
        var cv = SampleCv();
        var form = (Data)cv["form"];
        form["birthdate"] = "01.01.1990";
        form["driver"] = "B";
        var job = ((List<Data>)cv["experiences"])[0];
        job["description"] = "Giriş metni.\n- Birinci madde\n* İkinci madde\nSon not.";
        job["current"] = true;
        job["endDate"] = "";

        var paragraphs = Model.Paragraphs(cv).ToArray();
        var items = paragraphs.Where(p => p.Item2 == Model.ListItem).Select(p => p.Item1).ToArray();
        if (items.Length != 2 || items[0] != "Birinci madde" || items[1] != "İkinci madde") throw new Exception("Bullets not split: " + string.Join("|", items));
        if (!paragraphs.Any(p => p.Item2 == Model.Body && p.Item1 == "Son not.")) throw new Exception("Text after bullets lost.");
        string plain;
        using (L.Use("tr")) plain = Model.Plain(cv);
        if (!plain.Contains("• Birinci madde") || !plain.Contains("2021 – Halen")) throw new Exception("Plain text bullets or ongoing date: " + plain);
        using (L.Use("en")) if (!Model.Plain(cv).Contains("2021 – Present")) throw new Exception("English ongoing date.");
        if (!plain.Contains("01.01.1990")) throw new Exception("Birth date should show by default.");
        form["hideSensitive"] = true;
        plain = Model.Plain(cv);
        if (plain.Contains("01.01.1990") || !plain.Contains("B")) throw new Exception("Hidden personal details still exported.");
        if (plain.Contains("True") || plain.Contains("False")) throw new Exception("A check box value leaked into the export.");

        string word = Path.Combine(root, "bullets.docx");
        WordExport.Save(word, cv);
        using (var zip = new ZipArchive(File.OpenRead(word), ZipArchiveMode.Read))
        {
            string document = new StreamReader(zip.GetEntry("word/document.xml").Open()).ReadToEnd();
            var numbering = zip.GetEntry("word/numbering.xml");
            string rels = new StreamReader(zip.GetEntry("word/_rels/document.xml.rels").Open()).ReadToEnd();
            if (numbering == null || !rels.Contains("numbering.xml") || !document.Contains("w:val=\"ListBullet\"")) throw new Exception("Word bullet list.");
        }
        string pdf = Path.Combine(root, "bullets.pdf");
        PdfExport.Save(pdf, cv);
        string raw = System.Text.Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(pdf));
        if (!raw.Contains("/S /L") && !raw.Contains("/S/L")) throw new Exception("PDF list tag missing.");

        // Review: unchecked boxes are empty, unreadable dates and conflicting "ongoing" entries are reported.
        var review = Model.NewCv();
        ((Data)review["form"])["name"] = "Test";
        ((Data)review["form"])["email"] = "a@example.com";
        ((List<Data>)review["educations"]).Add(new Data { { "school", "" }, { "current", false } });
        ((List<Data>)review["experiences"]).Add(new Data { { "position", "A" }, { "startDate", "geçen yıl" }, { "endDate", "2024" }, { "current", true } });
        var findings = CvReview.Findings(review).Select(f => f.ToString()).ToArray();
        if (!findings.Any(f => f.Contains(L.T("kayıt boş", "entry is empty")))) throw new Exception("Empty entry with an unchecked box not reported.");
        if (!findings.Any(f => f.Contains("03/2024"))) throw new Exception("Unreadable date not reported.");
        if (!findings.Any(f => f.Contains(L.T("Halen", "Ongoing")))) throw new Exception("Conflicting ongoing entry not reported.");
    }

    private static void CheckAnnouncements()
    {
        using (var form = new Form { ShowInTaskbar = false, Opacity = 0 })
        {
            var button = new Button();
            form.Controls.Add(button);
            form.Show();
            if (!Speech.Announce(button, "Test")) throw new Exception("UI Automation notification was not raised.");
            Speech.Enabled = false;
            bool silent = !Speech.Announce(button, "Test");
            Speech.Enabled = true;
            if (!silent) throw new Exception("Announcements ignore the setting.");
            form.Hide();
        }
        // A dialog note is read once, with the first field, instead of with every field.
        using (var dialog = new FieldDialog("Test", "second"))
        {
            dialog.Note("Not metni.");
            dialog.Input("first", "Birinci", "", false);
            dialog.Input("second", "İkinci", "", false, false, "İpucu.");
            dialog.Show();
            Application.DoEvents();
            var boxes = Descendants(dialog).OfType<TextBox>().ToArray();
            if (boxes[1].AccessibleDescription != "Not metni. İpucu.") throw new Exception("Note not on the focused field: " + boxes[1].AccessibleDescription);
            if (!string.IsNullOrEmpty(boxes[0].AccessibleDescription)) throw new Exception("Note repeated on other fields.");
            dialog.Hide();
        }
    }

    private static void CheckProductInfo()
    {
        if (AppInfo.DisplayVersion != "2026.12.1") throw new Exception("Display version is " + AppInfo.DisplayVersion);
        if (AppInfo.Display(new Version(2026, 12, 1, 0)) != "2026.12.1") throw new Exception("Patch version display.");
        var company = (AssemblyCompanyAttribute)Attribute.GetCustomAttribute(typeof(AppInfo).Assembly, typeof(AssemblyCompanyAttribute));
        if (company == null || company.Company != "Selçuk Uçar") throw new Exception("Assembly company.");
        // Old 1.0.x clients must see the calendar release as newer.
        if (!(AppInfo.Version > new Version(1, 0, 1, 0))) throw new Exception("Calendar version is not newer than 1.0.1.");
        foreach (string language in new[] { "tr", "en" })
            using (L.Use(language))
            using (var editor = new Editor())
            {
                var commands = (List<ShortcutCommand>)typeof(Editor).GetField("commands", Private).GetValue(editor);
                foreach (string id in new[] { "whereAmI", "duplicateEntry" })
                    if (!commands.Any(c => c.Id == id)) throw new Exception("Missing command " + id);
                if (commands.Any(c => c.Menu.Length == 0)) throw new Exception("A command has no menu name.");
                string guide = HtmlGuide.Render(commands);
                foreach (string expected in new[] { "Ctrl+Enter", "F5", "Ctrl+D", "2026.12", L.T("Ekran okuyucu bildirimleri", "Screen reader announcements"), L.T("Madde işaretleri", "Bullets") })
                    if (!guide.Contains(System.Net.WebUtility.HtmlEncode(expected))) throw new Exception(language + " guide lacks " + expected);
                string about = (string)typeof(Editor).GetMethod("AboutText", Private).Invoke(editor, null);
                if (!about.Contains("Selçuk Uçar") || !about.Contains("2026.12") || !about.Contains("MIT")) throw new Exception("About text.");
            }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string title);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll")]
    private static extern IntPtr GetDlgItem(IntPtr dialog, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr window, System.Text.StringBuilder text, int length);
    [DllImport("user32.dll")]
    private static extern IntPtr PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern bool IsProcessDPIAware();

    /// <summary>Runs an action, presses the given button in every message box it opens and returns the box texts.</summary>
    private static List<string> AnswerBoxes(int button, Action action)
    {
        var texts = new List<string>();
        int own = System.Diagnostics.Process.GetCurrentProcess().Id;
        using (var timer = new Timer { Interval = 40 })
        {
            timer.Tick += delegate
            {
                IntPtr box = IntPtr.Zero;
                while ((box = FindWindowEx(IntPtr.Zero, box, "#32770", null)) != IntPtr.Zero)
                {
                    int process;
                    GetWindowThreadProcessId(box, out process);
                    IntPtr label = GetDlgItem(box, 0xFFFF);
                    if (process != own || label == IntPtr.Zero) continue;
                    var text = new System.Text.StringBuilder(1000);
                    GetWindowText(label, text, text.Capacity);
                    texts.Add(text.ToString());
                    // The only button of an OK box has the id of Cancel.
                    PostMessage(box, 0x0111, (IntPtr)(GetDlgItem(box, button) == IntPtr.Zero ? 2 : button), IntPtr.Zero);
                    return;
                }
            };
            timer.Start();
            action();
        }
        return texts;
    }

    private static void Pump(int milliseconds)
    {
        var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < until)
        {
            Application.DoEvents();
            System.Threading.Thread.Sleep(10);
        }
    }

    private static DialogResult TypeAndCancel(string confirmLabel, int button, out List<string> texts)
    {
        using (var dialog = new FieldDialog("Test", null, confirmLabel))
        {
            dialog.Input("text", "Metin", "ilk", true);
            dialog.Shown += delegate
            {
                Descendants(dialog).OfType<TextBox>().Single().Text = "kişisel metin";
                dialog.BeginInvoke((Action)(() => ((Button)dialog.CancelButton).PerformClick()));
            };
            var result = DialogResult.None;
            texts = AnswerBoxes(button, () => result = dialog.ShowDialog());
            return result;
        }
    }

    private static void CheckPrompts()
    {
        const int Ok = 1, Yes = 6;
        List<string> texts;
        // Leaving a form that sends text (AI, feedback, comparison) must offer to close it, never to "save", which would send.
        if (TypeAndCancel("&Gönder", Ok, out texts) != DialogResult.Cancel || texts.Count != 1 || !texts[0].Contains("kaybolur"))
            throw new Exception("Leaving a send dialog: " + string.Join("|", texts));
        if (TypeAndCancel(null, Yes, out texts) != DialogResult.OK || texts.Count != 1 || !texts[0].Contains("Kaydetmek"))
            throw new Exception("Leaving an editing form: " + string.Join("|", texts));
    }

    private static object Call(Editor editor, string name, params object[] values)
    {
        return typeof(Editor).GetMethod(name, Private).Invoke(editor, values);
    }

    private static T Member<T>(Editor editor, string name)
    {
        return (T)typeof(Editor).GetField(name, Private).GetValue(editor);
    }

    private static void CheckVisibleResults()
    {
        using (var editor = new Editor())
        {
            editor.Show();
            var status = Member<Label>(editor, "status");
            Call(editor, "ShowStatus", "Önceki işlem");
            Call(editor, "WhereAmI");
            if (!status.Text.StartsWith("Taslak:")) throw new Exception("F5 shows nothing on the screen: " + status.Text);
            if (Member<string>(editor, "lastOperation") != "Önceki işlem") throw new Exception("F5 replaced the last operation.");

            // Announcements on: no boxes. Off: main results are confirmed in a box, minor ones only in the status bar.
            var boxes = AnswerBoxes(1, () => { Call(editor, "Save", "Kayıt eklendi."); Pump(500); });
            if (boxes.Count != 0 || status.Text != "Kayıt eklendi.") throw new Exception("Unexpected box: " + string.Join("|", boxes));
            Speech.Enabled = false;
            try
            {
                boxes = AnswerBoxes(1, () => { Call(editor, "Save", "Kayıt eklendi."); Pump(600); });
                if (boxes.Count != 1 || boxes[0] != "Kayıt eklendi.") throw new Exception("Silent mode shows no confirmation.");
                boxes = AnswerBoxes(1, () => { Call(editor, "SetStatus", "Taşındı.", false); Pump(500); });
                if (boxes.Count != 0) throw new Exception("A minor result opened a box.");
            }
            finally { Speech.Enabled = true; }
        }
    }

    private static void CheckUpgradeAndDates(string root)
    {
        using (var editor = new Editor())
        {
            var commands = Member<List<ShortcutCommand>>(editor, "commands");
            // F5 was free before 2026.12, so an older settings file may use it for another command.
            string path = Path.Combine(root, "old-shortcuts.json");
            Model.Write(path, new Data { { "new", (int)Keys.F5 }, { "find", (int)(Keys.Control | Keys.K) }, { "import", "bozuk" } });
            var keys = Shortcuts.Load(path, commands);
            if (keys["new"] != Keys.F5 || keys["find"] != (Keys.Control | Keys.K) || keys["whereAmI"] != Keys.None || keys["import"] != (Keys.Control | Keys.O))
                throw new Exception("Custom shortcuts were lost after an update.");
        }

        Func<string, string, string[]> review = (start, end) =>
        {
            var cv = SampleCv();
            var job = ((List<Data>)cv["experiences"])[0];
            job["startDate"] = start;
            job["endDate"] = end;
            return CvReview.Findings(cv).Select(finding => finding.ToString()).ToArray();
        };
        foreach (string date in new[] { "03/2024", "2024", "Mart 2024", "mart 2024", "March 2024", "15.03.2024", "2024-03" })
            if (review(date, "ONGOING").Length != 0) throw new Exception("Valid date reported: " + date + " " + review(date, "ONGOING")[0]);
        if (review("2020", "unknown").Length != 1) throw new Exception("“unknown” was read as “now”.");
        if (review("Mayıs 2024", "Mart 2024").Length != 1 || review("15.03.2024", "Mart 2024").Length != 0) throw new Exception("Order of dates with month names.");

        var request = SampleCv();
        ((Data)request["form"])["refRequest"] = true;
        var last = Model.Paragraphs(request).Reverse().Take(2).ToArray();
        if (last[1].Item2 != Model.SectionHeading || last[1].Item1 != "Referanslar") throw new Exception("References sentence has no heading.");
    }

    private static void CheckFirstCv()
    {
        using (var editor = new Editor())
        {
            editor.Show();
            Call(editor, "AddDraft", "İlk CV", Model.NewCv(), null, null);
            var sections = Member<ListBox>(editor, "sections");
            var entries = Member<ListBox>(editor, "entries");
            var status = Member<Label>(editor, "status");
            if (!sections.GetItemText(sections.Items[0]).EndsWith("henüz boş")) throw new Exception("Empty personal section is not announced.");
            if (!((string)Call(editor, "Progress")).Contains("0 / 10")) throw new Exception("Progress of an empty CV: " + Call(editor, "Progress"));

            // Enter in an empty section opens the form for the first entry; saving it blank adds nothing.
            sections.SelectedIndex = 2;
            string title = null;
            FillNext(dialog => { title = dialog.Text; });
            Call(editor, "Edit", false, null);
            if (title == null || !title.Contains("yeni kayıt")) throw new Exception("First entry form: " + title);
            if (entries.Items.Count != 0 || !status.Text.Contains("boş")) throw new Exception("A blank entry was added: " + status.Text);
            FillNext(dialog => Descendants(dialog).OfType<TextBox>().First().Text = "Eğitmen");
            Call(editor, "Edit", false, null);
            if (entries.Items.Count != 2 || !status.Text.Contains("Eğitmen")) throw new Exception("Added entry is not described: " + status.Text);
            if (!((string)Call(editor, "Progress")).Contains("1 / 10")) throw new Exception("Progress after one entry: " + Call(editor, "Progress"));

            // The same keys work in every section, without Tab: Enter goes in, Esc goes back.
            sections.Focus();
            Press(sections, Keys.Enter);
            if (!entries.Focused || entries.SelectedIndex != 0) throw new Exception("Enter does not lead to the entries.");
            entries.SelectedIndex = 1;
            title = null;
            FillNext(dialog => { title = dialog.Text; Descendants(dialog).OfType<TextBox>().First().Text = "Editör"; });
            Press(entries, Keys.Enter);
            if (title == null || !title.Contains("yeni kayıt") || entries.Items.Count != 3 || entries.SelectedIndex != 1)
                throw new Exception("The last row does not add an entry: " + title);
            FillNext(dialog => { title = dialog.Text; });
            Press(entries, Keys.Enter);
            if (!title.Contains("Editör")) throw new Exception("Enter does not edit the selected entry: " + title);
            Press(entries, Keys.Escape);
            if (!sections.Focused) throw new Exception("Esc does not lead back to the sections.");
            entries.SelectedIndex = 2;
            Call(editor, "Remove");
            if (entries.Items.Count != 3) throw new Exception("The new entry row could be deleted.");
            for (int i = 0; i < sections.Items.Count; i++)
            {
                if (i == 2) continue;
                sections.SelectedIndex = i;
                title = null;
                FillNext(dialog => { title = dialog.Text; });
                Press(sections, Keys.Enter);
                if (title == null) throw new Exception("Enter opens no form in " + sections.GetItemText(sections.Items[i]));
            }
        }
    }

    private static void Press(Control control, Keys key)
    {
        PostMessage(control.Handle, 0x0100, (IntPtr)(int)key, IntPtr.Zero);
        Pump(150);
    }

    private static void FillNext(Action<FieldDialog> fill)
    {
        var timer = new Timer { Interval = 40 };
        timer.Tick += delegate
        {
            var dialog = Application.OpenForms.OfType<FieldDialog>().FirstOrDefault();
            if (dialog == null) return;
            timer.Dispose();
            fill(dialog);
            ((Button)dialog.AcceptButton).PerformClick();
        };
        timer.Start();
    }

    private static void CheckScreenSupport()
    {
        if (!IsProcessDPIAware()) throw new Exception("The program does not support display scaling.");
        if (Environment.OSVersion.Version.Major < 10) throw new Exception("Windows version is reported as " + Environment.OSVersion.Version);
        using (var form = new Form { MinimumSize = new System.Drawing.Size(5000, 4000), ShowInTaskbar = false })
        {
            Ui.KeepOnScreen(form);
            form.Show();
            Application.DoEvents();
            if (!Screen.FromControl(form).WorkingArea.Contains(form.Bounds)) throw new Exception("A large window does not fit the screen: " + form.Bounds);
            form.Hide();
        }
        using (var editor = new Editor())
        {
            Call(editor, "ApplyPreferences", new Preferences { TextSize = 2 });
            if (editor.MainMenuStrip.Items[0].Font.Size < editor.Font.Size) throw new Exception("Menus ignore the text size.");
        }
    }

    private static void CheckAccessibilityImprovements()
    {
        var improvements = typeof(Form).Assembly.GetType("System.AccessibilityImprovements");
        for (int level = 1; level <= 5; level++)
        {
            var property = improvements.GetProperty("Level" + level, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (!(bool)property.GetValue(null, null)) throw new Exception("WinForms accessibility improvements level " + level + " is off.");
        }
    }

    private static char AccessKey(string text)
    {
        for (int i = 0; i < text.Length - 1; i++)
        {
            if (text[i] != '&') continue;
            if (text[i + 1] == '&') { i++; continue; }
            return char.ToUpper(text[i + 1], System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
        }
        return '\0';
    }

    private static void Unique(string scope, IEnumerable<string> texts)
    {
        var keys = texts.Select(text => new { text, key = AccessKey(text) }).Where(item => item.key != '\0').ToArray();
        var duplicate = keys.GroupBy(item => item.key).FirstOrDefault(group => group.Count() > 1);
        if (duplicate != null)
            throw new Exception(scope + ": access key " + duplicate.Key + " is used by " + string.Join(", ", duplicate.Select(item => item.text)));
    }

    private static void CheckAccessKeys(string language)
    {
        using (var editor = new Editor())
        {
            var menus = editor.MainMenuStrip.Items.OfType<ToolStripMenuItem>().ToArray();
            foreach (var menu in menus)
                Unique(language + " menu " + menu.Text, menu.DropDownItems.OfType<ToolStripMenuItem>().Select(item => item.Text));
            var window = menus.Select(menu => menu.Text).Concat(Descendants(editor)
                .Where(control => control is Label || control is Button || control is CheckBox).Select(control => control.Text));
            Unique(language + " main window", window);
        }
        using (var dialog = new PreferencesDialog(new Preferences(), Path.Combine(AppPaths.Profile, "unused-keys.dat")))
            Unique(language + " settings", Descendants(dialog).Where(control => control is Label || control is Button || control is CheckBox).Select(control => control.Text));
    }

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static void CheckShortcutRules()
    {
        Keys keys;
        foreach (string reserved in new[] { "Alt+D", "Alt+Shift+K", "Ctrl+C", "Ctrl+V", "Ctrl+X", "Ctrl+A" })
            if (Shortcuts.TryParse(reserved, out keys)) throw new Exception(reserved + " should be reserved.");
        foreach (string allowed in new[] { "Ctrl+Shift+P", "F8", "Ctrl+Z", "Ctrl+Alt+D", "Ctrl+Shift+C", "Ctrl+Virgül", "Ctrl+Comma", "Ctrl+,", "Ctrl+Nokta", "Ctrl+." })
            if (!Shortcuts.TryParse(allowed, out keys)) throw new Exception(allowed + " should be allowed.");
    }

    private static Data SampleCv()
    {
        var cv = Model.NewCv();
        var form = (Data)cv["form"];
        form["name"] = "Çağrı Örnek";
        form["email"] = "ornek@example.com";
        ((List<Data>)cv["experiences"]).Add(new Data {
            { "position", "Erişilebilirlik Uzmanı" }, { "company", "Örnek Teknoloji" },
            { "startDate", "2021" }, { "endDate", "2025" }, { "description", "Ekran okuyucu testleri." }
        });
        ((List<Data>)cv["languages"]).Add(new Data { { "name", "İngilizce" }, { "level", "B2" } });
        return cv;
    }

    private static void CheckDraftArchiveImport(string root)
    {
        // An archived library, as the installer writes it on reinstallation.
        string archive = Path.Combine(root, "taslaklar-onceki-test.json");
        Model.Write(archive, new Data { { "active", 1 }, { "drafts", new[] {
            new Data { { "name", "Birinci" }, { "data", SampleCv() } },
            new Data { { "name", "İkinci" }, { "data", Model.NewCv() }, { "outputLanguage", "en" } }
        } } });
        object content = Model.Read(archive);
        if (!Model.IsLibrary(content)) throw new Exception("Archive not recognised as a library.");
        int active;
        var drafts = Model.ReadDrafts(content, out active);
        if (drafts.Count != 2 || active != 1 || Model.Value(drafts[1], "outputLanguage") != "en" || Model.Name((Data)drafts[0]["data"]) != "Çağrı Örnek")
            throw new Exception("Archive drafts were not read correctly.");
        if (Model.IsLibrary(SampleCv())) throw new Exception("A single CV was taken for a library.");
    }

    private static void CheckOutputs(string root)
    {
        var cv = SampleCv();
        var paragraphs = Model.Paragraphs(cv).ToArray();
        if (!paragraphs.Any(p => p.Item2 == 3 && p.Item1 == "Erişilebilirlik Uzmanı — Örnek Teknoloji"))
            throw new Exception("Experience entry is not a heading.");
        if (paragraphs.Any(p => p.Item2 == 3 && p.Item1.Contains("İngilizce"))) throw new Exception("Language rows should stay body text.");

        string english;
        using (L.Use("en")) english = Model.Plain(cv);
        string turkish;
        using (L.Use("tr")) turkish = Model.Plain(cv);
        if (!english.Contains("Work experience") || !turkish.Contains("İş deneyimi")) throw new Exception("Output language headings.");

        string word = Path.Combine(root, "entries.docx");
        WordExport.Save(word, cv);
        using (var zip = new ZipArchive(File.OpenRead(word), ZipArchiveMode.Read))
        {
            string document = new StreamReader(zip.GetEntry("word/document.xml").Open()).ReadToEnd();
            string core = new StreamReader(zip.GetEntry("docProps/core.xml").Open()).ReadToEnd();
            string rels = new StreamReader(zip.GetEntry("_rels/.rels").Open()).ReadToEnd();
            if (!document.Contains("w:val=\"Heading2\"")) throw new Exception("Word entry heading.");
            if (!core.Contains("<dc:title>Çağrı Örnek</dc:title>") || !rels.Contains("docProps/core.xml")) throw new Exception("Word document title.");
        }
        PdfExport.Save(Path.Combine(root, "entries.pdf"), cv);
    }

    private static void CheckSectionCountsAndBackup()
    {
        using (var editor = new Editor())
        {
            editor.Show();
            var sections = (ListBox)typeof(Editor).GetField("sections", Private).GetValue(editor);
            var documents = (List<Data>)typeof(Editor).GetField("documents", Private).GetValue(editor);
            var cv = (Data)documents[(int)typeof(Editor).GetField("active", Private).GetValue(editor)]["data"];
            ((List<Data>)cv["experiences"]).Add(new Data { { "position", "Test" } });
            sections.SelectedIndex = 2;
            typeof(Editor).GetMethod("Save", Private).Invoke(editor, new object[] { null });
            typeof(Editor).GetMethod("Save", Private).Invoke(editor, new object[] { null });
            typeof(Editor).GetMethod("RenderRows", Private).Invoke(editor, new object[] { 0 });
            string text = sections.GetItemText(sections.Items[2]);
            if (!text.EndsWith(L.T(", 1 kayıt", ", 1 entry"))) throw new Exception("Section count missing: " + text);
            if (sections.SelectedIndex != 2) throw new Exception("Section selection lost.");
            var entries = (ListBox)typeof(Editor).GetField("entries", Private).GetValue(editor);
            if (!entries.AccessibleName.StartsWith(L.Field("İş deneyimi"))) throw new Exception("Entries list name lacks the section.");
            if (!File.Exists(Path.Combine(AppPaths.Data, "taslaklar.json.bak"))) throw new Exception("Library backup missing.");
        }
    }

    private static void CheckUnsavedChanges()
    {
        using (var dialog = new FieldDialog("Test"))
        {
            dialog.Input("summary", "Özet", "ilk", true);
            dialog.Show();
            var changed = typeof(FieldDialog).GetMethod("Changed", Private);
            if ((bool)changed.Invoke(dialog, null)) throw new Exception("Unchanged dialog reported changes.");
            var box = Descendants(dialog).OfType<TextBox>().Single();
            if (!box.AccessibleDescription.Contains("Ctrl+Enter")) throw new Exception("Ctrl+Enter hint missing.");
            if (box.Height < dialog.Font.Height * 5) throw new Exception("Multi-line field too short.");
            box.Text = "değişti";
            if (!(bool)changed.Invoke(dialog, null)) throw new Exception("Change was not detected.");
            box.Text = "ilk";
            dialog.Hide();
        }
    }
}
