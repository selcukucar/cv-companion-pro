using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

using Data = System.Collections.Generic.Dictionary<string, object>;

internal sealed class Section
{
    public readonly string Key;
    private readonly string name;
    public string Name { get { return L.Field(name); } }
    public readonly string[][] Fields;

    public Section(string key, string name, string fields)
    {
        Key = key;
        this.name = name;
        Fields = fields.Split('|').Select(f => f.Split('=')).ToArray();
    }

    public override string ToString() { return Name; }
}

internal static class Model
{
    public static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    // Field labels: a trailing * marks a multi-line field, a trailing ? a check box.
    public static readonly Section[] Sections = {
        new Section("form", "Kişisel bilgiler", "name=Ad soyad|title=Mesleki unvan|email=E-posta|phone=Telefon|city=Şehir|linkedin=LinkedIn|website=Web sitesi|birthdate=Doğum tarihi|nationality=Uyruk|military=Askerlik durumu|driver=Sürücü belgesi|marital=Medeni durum|hideSensitive=Doğum tarihi, uyruk, askerlik ve medeni durumu çıktıda gösterme?"),
        new Section("form", "Özet ve beceriler", "summary=Profesyonel özet*|skills=Beceriler*|hobbies=Hobiler*|refRequest=Referanslar talep üzerine paylaşılır?"),
        new Section("experiences", "İş deneyimi", "position=Pozisyon|company=Şirket|location=Konum|startDate=Başlangıç (AA/YYYY)|endDate=Bitiş (AA/YYYY)|current=Halen burada çalışıyorum?|description=Görevler ve Başarılar*"),
        new Section("educations", "Eğitim", "school=Okul / Kurum|degree=Bölüm / Derece|gpa=Not Ortalaması|startDate=Başlangıç|endDate=Bitiş|current=Halen devam ediyor?|note=Notlar (opsiyonel)"),
        new Section("certifications", "Sertifikalar", "name=Sertifika Adı|issuer=Veren Kurum|date=Tarih|credential=Belge No / Link"),
        new Section("projects", "Projeler", "name=Proje Adı|role=Rolünüz|link=Link (opsiyonel)|description=Açıklama ve Teknolojiler*"),
        new Section("awards", "Ödüller ve yayınlar", "title=Başlık|issuer=Veren / Yayınlayan|date=Tarih|description=Açıklama (opsiyonel)"),
        new Section("volunteers", "Gönüllülük", "org=Kurum|role=Rol|startDate=Başlangıç|endDate=Bitiş|current=Halen devam ediyor?|description=Açıklama*"),
        new Section("languages", "Diller", "name=Dil|level=Seviye"),
        new Section("references", "Referanslar", "name=Ad Soyad|title=Ünvan ve Şirket|email=E-posta|phone=Telefon")
    };
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
    public static object Get(Data data, string key)
    {
        object value;
        return data != null && data.TryGetValue(key, out value) ? value : null;
    }

    public static string Value(Data data, string key) { return Convert.ToString(Get(data, key), CultureInfo.InvariantCulture) ?? ""; }

    public static bool IsFlag(string[] field) { return field[1].EndsWith("?"); }

    public static bool Checked(Data data, string key) { return Equals(Get(data, key), true); }

    /// <summary>Fields left out of exports when "hide personal details" is checked; common practice outside Türkiye.</summary>
    public static readonly string[] SensitiveFields = { "birthdate", "nationality", "military", "marital" };

    /// <summary>Paragraph levels: 2 = name, 1 = section heading, 3 = entry heading, 0 = body text, 4 = bullet list item.</summary>
    public const int Body = 0, SectionHeading = 1, Title = 2, EntryHeading = 3, ListItem = 4;

    private static readonly string[] BulletMarkers = { "- ", "* ", "• ", "– ", "· " };

    /// <summary>A line that starts with -, *, • or – followed by a space is a bullet; returns its text or null.</summary>
    public static string BulletText(string line)
    {
        string trimmed = line.TrimStart();
        foreach (string marker in BulletMarkers)
            if (trimmed.StartsWith(marker, StringComparison.Ordinal))
            {
                string text = trimmed.Substring(marker.Length).Trim();
                return text.Length > 0 ? text : null;
            }
        return null;
    }

    /// <summary>Splits body text into plain paragraphs and bullet list items.</summary>
    private static IEnumerable<Tuple<string, int>> BodyBlocks(string text)
    {
        var plain = new List<string>();
        foreach (string line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            string bullet = BulletText(line);
            if (bullet == null)
            {
                plain.Add(line);
                continue;
            }
            string before = string.Join(Environment.NewLine, plain).Trim();
            plain.Clear();
            if (before.Length > 0) yield return Tuple.Create(before, Body);
            yield return Tuple.Create(bullet, ListItem);
        }
        string rest = string.Join(Environment.NewLine, plain).Trim();
        if (rest.Length > 0) yield return Tuple.Create(rest, Body);
    }

    public static Data NewCv()
    {
        var data = new Data { { "form", new Data() } };
        foreach (Section section in Sections.Skip(2))
            data[section.Key] = new List<Data>();
        return data;
    }

    public static Data CopyCv(Data cv)
    {
        return Normalize(Json.DeserializeObject(Json.Serialize(cv)));
    }

    public static object Read(string path)
    {
        if (new FileInfo(path).Length > 32L * 1024 * 1024)
            throw new InvalidDataException(L.T("JSON dosyası en fazla 32 MB olabilir.", "The JSON file cannot exceed 32 MB."));
        return Json.DeserializeObject(File.ReadAllText(path));
    }

    public static void Write(string path, object value, string backup = null)
    {
        string content = Json.Serialize(value);
        AtomicWrite(path, temporary => File.WriteAllText(temporary, content, new UTF8Encoding(false)), backup);
    }

    public static void AtomicWrite(string path, string content)
    {
        AtomicWrite(path, temporary => File.WriteAllText(temporary, content, new UTF8Encoding(false)));
    }

    /// <param name="backup">When given, the previous file is kept at this path.</param>
    public static void AtomicWrite(string path, Action<string> write, string backup = null)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            write(temporary);
            if (!File.Exists(path)) File.Move(temporary, path);
            else
                try { File.Replace(temporary, path, backup, true); }
                catch (IOException)
                {
                    // Windows may stop halfway, after moving the old file away. The new file must then take its place.
                    if (File.Exists(path) || !File.Exists(temporary)) throw;
                    File.Move(temporary, path);
                }
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    /// <summary>True for a draft library (taslaklar.json or an archived taslaklar-onceki-*.json).</summary>
    public static bool IsLibrary(object value) { return Get(value as Data, "drafts") is object[]; }

    public static List<Data> ReadDrafts(object value, out int active)
    {
        var library = value as Data;
        var saved = Get(library, "drafts") as object[];
        if (saved == null || saved.Length == 0) throw new InvalidDataException(L.T("Taslak listesi bulunamadı.", "The draft list could not be found."));
        var loaded = new List<Data>();
        foreach (object entry in saved)
        {
            var item = entry as Data;
            if (item == null) throw new InvalidDataException(L.T("Taslak listesi geçersiz.", "The draft list is invalid."));
            var draft = new Data { { "name", Value(item, "name") }, { "data", Normalize(Get(item, "data")) } };
            string language = Value(item, "outputLanguage");
            if (language == "tr" || language == "en") draft["outputLanguage"] = language;
            loaded.Add(draft);
        }
        active = Math.Max(0, Math.Min(loaded.Count - 1, Convert.ToInt32(Get(library, "active"), CultureInfo.InvariantCulture)));
        return loaded;
    }

    public static Data Normalize(object value)
    {
        var input = value as Data;
        var form = Get(input, "form") as Data;
        if (form == null) throw new InvalidDataException(L.T("Öz geçmişin form alanı bulunamadı.", "The CV form data could not be found."));
        var cv = NewCv();
        cv["form"] = form;
        if (Get(input, "photo") is string) cv["photo"] = input["photo"];
        foreach (Section section in Sections.Skip(2))
        {
            object entries = Get(input, section.Key);
            if (entries == null) continue;
            var rows = entries as object[];
            if (rows == null || rows.Any(row => !(row is Data)))
                throw new InvalidDataException(section.Name + L.T(" listesi geçersiz.", " entries are invalid."));
            cv[section.Key] = rows.Cast<Data>().ToList();
        }
        return cv;
    }

    public static string Name(Data cv)
    {
        string name = Value((Data)cv["form"], "name").Trim();
        return name.Length == 0 ? L.T("İsimsiz öz geçmiş", "Untitled CV") : name;
    }

    public static string EntryName(Section section, Data row, int index)
    {
        return (index + 1) + ". " + EntryTitle(section, row);
    }

    public static string EntryTitle(Section section, Data row)
    {
        string title = string.Join(" · ", section.Fields.Take(2).Select(f => Value(row, f[0]).Trim()).Where(v => v.Length > 0));
        return title.Length == 0 ? L.T("Boş kayıt", "Empty entry") : title;
    }

    /// <summary>True when none of the section's fields are filled in; an unchecked box counts as empty.</summary>
    public static bool IsBlank(Section section, Data values)
    {
        return section.Fields.All(field => IsFlag(field) ? !Checked(values, field[0]) : string.IsNullOrWhiteSpace(Value(values, field[0])));
    }

    public static IEnumerable<Tuple<string, int>> Paragraphs(Data cv)
    {
        var form = (Data)cv["form"];
        yield return Tuple.Create(Name(cv), 2);
        string title = Value(form, "title").Trim();
        if (title.Length > 0) yield return Tuple.Create(title, 0);

        var contact = Sections[0].Fields.Skip(2).Take(5)
            .Select(field => Labeled(L.Field(field[1]), Value(form, field[0])));
        string contactLine = JoinValues(" · ", contact);
        if (contactLine.Length > 0) yield return Tuple.Create(contactLine, 0);

        bool hide = Checked(form, "hideSensitive");
        foreach (var field in Sections[0].Fields.Skip(7))
        {
            if (IsFlag(field) || hide && SensitiveFields.Contains(field[0])) continue;
            string line = Labeled(L.Field(field[1]), Value(form, field[0]));
            if (line.Length > 0) yield return Tuple.Create(line, 0);
        }
        foreach (var field in Sections[1].Fields.Take(3))
        {
            string value = Value(form, field[0]).Trim();
            if (value.Length == 0) continue;
            yield return Tuple.Create(L.Field(field[1]), 1);
            foreach (var block in BodyBlocks(value)) yield return block;
        }
        foreach (Section section in Sections.Skip(2))
        {
            var entries = ((List<Data>)cv[section.Key]).Select(row => FormatEntry(section, row))
                .Where(entry => entry.Item1.Length > 0 || entry.Item2.Length > 0).ToArray();
            if (entries.Length == 0) continue;
            yield return Tuple.Create(section.Name, 1);
            foreach (var entry in entries)
            {
                if (entry.Item1.Length > 0) yield return Tuple.Create(entry.Item1, 3);
                foreach (var block in BodyBlocks(entry.Item2)) yield return block;
            }
        }
        if (Equals(Get(form, "refRequest"), true))
        {
            // Without its own heading the sentence would seem to belong to the previous section.
            if (((List<Data>)cv["references"]).Count == 0)
                yield return Tuple.Create(Sections.Last().Name, SectionHeading);
            yield return Tuple.Create(L.T("Referanslar talep üzerine paylaşılır.", "References are available on request."), 0);
        }
    }

    /// <summary>Returns the entry heading (empty for one-line entries) and its body text.</summary>
    private static Tuple<string, string> FormatEntry(Section section, Data row)
    {
        switch (section.Key)
        {
            case "experiences":
                return Tuple.Create(
                    JoinValues(" — ", new[] { Value(row, "position"), Value(row, "company") }),
                    JoinValues(Environment.NewLine, new[] {
                        JoinValues(" · ", new[] { DateRange(row), Labeled(L.T("Konum", "Location"), Value(row, "location")) }),
                        Value(row, "description")
                    }));
            case "educations":
                return Tuple.Create(
                    JoinValues(" — ", new[] { Value(row, "school"), Value(row, "degree") }),
                    JoinValues(Environment.NewLine, new[] {
                        JoinValues(" · ", new[] { DateRange(row), Labeled(L.T("Not ortalaması", "Grade point average"), Value(row, "gpa")) }),
                        Value(row, "note")
                    }));
            case "volunteers":
                return Tuple.Create(
                    JoinValues(" — ", new[] { Value(row, "org"), Value(row, "role") }),
                    JoinValues(Environment.NewLine, new[] { DateRange(row), Value(row, "description") }));
            case "languages":
                return Tuple.Create("", JoinValues(" — ", new[] { Value(row, "name"), Labeled(L.T("Seviye", "Level"), Value(row, "level")) }));
            default:
                return Tuple.Create(Value(row, section.Fields[0][0]).Trim(),
                    JoinValues(Environment.NewLine, section.Fields.Skip(1).Where(field => !IsFlag(field)).Select(field => Value(row, field[0]))));
        }
    }

    private static string DateRange(Data row)
    {
        string start = Value(row, "startDate").Trim();
        string end = Checked(row, "current") ? L.T("Halen", "Present") : Value(row, "endDate").Trim();
        if (start.Length > 0 && end.Length > 0) return L.T("Tarih: ", "Date: ") + start + " – " + end;
        return start.Length > 0 ? Labeled(L.T("Başlangıç", "Start date"), start) : Labeled(L.T("Bitiş", "End date"), end);
    }

    private static string Labeled(string label, string value)
    {
        value = value.Trim();
        return value.Length == 0 ? "" : label + ": " + value;
    }

    private static string JoinValues(string separator, IEnumerable<string> values)
    {
        return string.Join(separator, values.Select(value => value.Trim()).Where(value => value.Length > 0));
    }

    public static string Plain(Data cv)
    {
        return string.Join(Environment.NewLine, Paragraphs(cv).Select(p =>
            (p.Item2 == SectionHeading || p.Item2 == EntryHeading ? Environment.NewLine : "") +
            (p.Item2 == ListItem ? "• " : "") + p.Item1));
    }
}

internal sealed class FieldReference
{
    public readonly Section Section;
    public readonly int Row;
    public readonly string Field;
    private readonly string message;

    public FieldReference(Section section, int row, string field, string message)
    {
        Section = section;
        Row = row;
        Field = field;
        this.message = message;
    }

    public override string ToString() { return message; }
}