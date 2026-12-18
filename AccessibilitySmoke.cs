using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Data = System.Collections.Generic.Dictionary<string, object>;

// Checks the 1.0.1 accessibility and data-safety fixes. Build with: .\Build.ps1 -TestSource AccessibilitySmoke.cs
internal static class ReleaseSmoke
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    [STAThread]
    static void Main(string[] args)
    {
        string root = args[0];
        Application.EnableVisualStyles();
        CheckAccessibilityImprovements();
        foreach (string language in new[] { "tr", "en" })
            using (L.Use(language))
                CheckAccessKeys(language);
        CheckShortcutRules();
        CheckDraftArchiveImport(root);
        CheckOutputs(root);
        CheckSectionCountsAndBackup();
        CheckUnsavedChanges();
        Console.WriteLine("Accessibility switches, unique access keys, shortcut rules, archive import, entry headings, output language, section counts, library backup and unsaved-change detection passed.");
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
        foreach (string allowed in new[] { "Ctrl+Shift+P", "F8", "Ctrl+Z", "Ctrl+Alt+D", "Ctrl+Shift+C" })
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
