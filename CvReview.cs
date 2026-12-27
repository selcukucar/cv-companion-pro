using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Mail;
using System.Text.RegularExpressions;
using Data = System.Collections.Generic.Dictionary<string, object>;

internal static class CvReview
{
    private static readonly string[] DayFormats = { "d.M.yyyy", "d/M/yyyy", "yyyy-MM-dd" };
    private static readonly string[] MonthFormats = { "M/yyyy", "M.yyyy", "yyyy-MM", "MMMM yyyy", "MMM yyyy" };

    public static string OutputNotes { get { return
        L.T("Word çıktısında bölümler Başlık 1, iş ve eğitim gibi kayıtlar Başlık 2 olarak işaretlenir. ", "In Word, sections use Heading 1 and entries such as jobs and schools use Heading 2. ") +
        L.T("Açıklamalarda satırı tire ve boşlukla (- ) başlatırsanız, Word ve PDF’te gerçek madde işaretli liste oluşur. ",
            "Start a line in a description with a hyphen and a space (- ) to create a real bulleted list in Word and PDF. ") +
        L.T("PDF çıktısı, başlık etiketleri ve yer imleri içerir. Başlık gezinmesi için etiketli PDF destekleyen bir okuyucu kullanın.",
            "PDF exports include heading tags and bookmarks. Use a reader that supports tagged PDFs for heading navigation."); } }

    public static IEnumerable<FieldReference> Findings(Data cv)
    {
        var personal = Model.Sections[0];
        var form = (Data)cv["form"];
        if (Blank(form, "name"))
            yield return new FieldReference(personal, 0, "name", L.T("Kişisel bilgiler, Ad soyad: adınızı girin.", "Personal information, Full name: enter your name."));
        if (Blank(form, "email") && Blank(form, "phone") && Blank(form, "website") && Blank(form, "linkedin"))
            yield return new FieldReference(personal, 0, "email", L.T("Kişisel bilgiler: en az bir iletişim yöntemi ekleyin.", "Personal information: add at least one contact method."));
        if (!ValidEmail(Model.Value(form, "email")))
            yield return new FieldReference(personal, 0, "email", L.T("Kişisel bilgiler, E-posta: adresin yazımını kontrol edin.", "Personal information, Email: check the address."));
        foreach (var field in new[] { "linkedin", "website" })
            if (!ValidLink(Model.Value(form, field)))
                yield return new FieldReference(personal, 0, field, L.T("Kişisel bilgiler, ", "Personal information, ") + (field == "linkedin" ? "LinkedIn" : L.T("Web sitesi", "Website")) + L.T(": http:// veya https:// ile başlayan tam adresi girin.", ": enter a full address starting with http:// or https://."));

        foreach (Section section in Model.Sections.Skip(2))
        {
            var rows = (List<Data>)cv[section.Key];
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var label = string.Format(L.T("{0}, {1}. kayıt", "{0}, entry {1}"), section.Name, i + 1);
                if (section.Fields.All(field => Blank(row, field[0])))
                {
                    yield return new FieldReference(section, i, section.Fields[0][0], label + L.T(": kayıt boş. Alanları doldurun veya kaydı silin.", ": this entry is empty. Fill in the fields or delete the entry."));
                    continue;
                }
                if (Blank(row, section.Fields[0][0]))
                    yield return new FieldReference(section, i, section.Fields[0][0], label + ": " + L.Field(section.Fields[0][1]) + L.T(" alanı boş.", " is empty."));
                if (ReversedDates(row))
                    yield return new FieldReference(section, i, "endDate", label + L.T(": bitiş tarihi başlangıç tarihinden önce.", ": the end date is before the start date."));
                if (Model.Checked(row, "current") && !Blank(row, "endDate"))
                    yield return new FieldReference(section, i, "endDate", label + L.T(": “Halen devam ediyor” seçili, ama bitiş tarihi de girilmiş. Çıktıda “Halen” yazılır; bitiş tarihini silin.",
                        ": “Ongoing” is checked but an end date is also entered. Exports show “Present”; clear the end date."));
                foreach (string key in new[] { "startDate", "endDate", "date" })
                    if (!Blank(row, key) && !(key == "endDate" && Model.Checked(row, "current")) && !ReadableDate(Model.Value(row, key)))
                        yield return new FieldReference(section, i, key, label + ", " + L.Field(section.Fields.First(field => field[0] == key)[1]) +
                            L.T(": tarih anlaşılamadı. Örneğin 03/2024 veya 2024 yazın.", ": the date was not recognized. Write it like 03/2024 or 2024."));
                if (section.Key == "references" && !ValidEmail(Model.Value(row, "email")))
                    yield return new FieldReference(section, i, "email", label + L.T(", E-posta: adresin yazımını kontrol edin.", ", Email: check the address."));
                if (section.Key == "projects" && !ValidLink(Model.Value(row, "link")))
                    yield return new FieldReference(section, i, "link", label + L.T(", Link: http:// veya https:// ile başlayan tam adresi girin.", ", Link: enter a full address starting with http:// or https://."));
            }
        }
    }

    // An unchecked box counts as empty.
    private static bool Blank(Data values, string key)
    {
        object value = Model.Get(values, key);
        return value is bool ? !(bool)value : string.IsNullOrWhiteSpace(Model.Value(values, key));
    }

    private static readonly string[] OngoingWords = { "halen", "devam", "günümüz", "present", "current", "ongoing", "now" };

    /// <summary>True for dates such as 03/2024, 2024, Mart 2024 or 15.03.2024, and for words like "Halen" or "Present".</summary>
    private static bool ReadableDate(string text)
    {
        DateTime first, last;
        if (TryPeriod(text, out first, out last)) return true;
        string[] words = Regex.Split(text, @"[^\p{L}]+");
        return words.Any(word => OngoingWords.Any(ongoing =>
            string.Equals(word, ongoing, StringComparison.OrdinalIgnoreCase) || word.ToLower(Model.Turkish) == ongoing));
    }

    /// <summary>Reads a day, month or year; <paramref name="last"/> is the last day of that period.</summary>
    private static bool TryPeriod(string text, out DateTime first, out DateTime last)
    {
        text = text.Trim();
        foreach (var culture in new[] { CultureInfo.InvariantCulture, Model.Turkish })
        {
            if (DateTime.TryParseExact(text, DayFormats, culture, DateTimeStyles.None, out first))
            {
                last = first;
                return true;
            }
            if (DateTime.TryParseExact(text, MonthFormats, culture, DateTimeStyles.None, out first))
            {
                last = new DateTime(first.Year, first.Month, DateTime.DaysInMonth(first.Year, first.Month));
                return true;
            }
            if (DateTime.TryParseExact(text, "yyyy", culture, DateTimeStyles.None, out first))
            {
                last = new DateTime(first.Year, 12, 31);
                return true;
            }
        }
        first = last = default(DateTime);
        return false;
    }

    private static bool ValidEmail(string value)
    {
        value = value.Trim();
        if (value.Length == 0) return true;
        try
        {
            var address = new MailAddress(value);
            return address.Address == value && address.Host.Contains(".");
        }
        catch (FormatException) { return false; }
    }

    private static bool ValidLink(string value)
    {
        value = value.Trim();
        if (value.Length == 0) return true;
        Uri uri;
        return Uri.TryCreate(value, UriKind.Absolute, out uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
            !string.IsNullOrEmpty(uri.Host);
    }

    private static bool ReversedDates(Data row)
    {
        if (Model.Checked(row, "current")) return false;
        DateTime start, end, ignored;
        // An end date given as a month or year includes that whole period.
        return TryPeriod(Model.Value(row, "startDate"), out start, out ignored) &&
            TryPeriod(Model.Value(row, "endDate"), out ignored, out end) && end < start;
    }
}
