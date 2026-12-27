using System.Collections.Generic;
using System.Net;
using System.Text;

internal static class HtmlGuide
{
    // Each topic: id, Turkish title, English title, Turkish paragraphs, English paragraphs. Paragraphs are separated by |.
    private static readonly string[,] Topics = {
        {"start", "Başlangıç ve klavyeyle gezinme", "Getting started and keyboard navigation",
            "Program açıldığında odak CV bölümleri listesindedir. Ok tuşlarıyla bölüm seçin; ekran okuyucu her bölümün adını ve kayıt sayısını söyler, örneğin “İş deneyimi, 3 kayıt”. Tab sonraki denetime, Shift+Tab önceki denetime geçer. Alt menü çubuğunu açar; menülerde ok tuşlarıyla dolaşın. Esc pencereleri kapatır.|" +
            "Ana penceredeki düğmelerin altı çizili harfleri vardır: Alt+N Düzenle, Alt+K Kayıt ekle, Alt+S Sil, Alt+R Yukarı taşı, Alt+Ğ Aşağı taşı. Alt+E Etkin taslak listesine, Alt+B bölüm listesine gider.|" +
            "Nerede olduğunuzu unutursanız F5’e basın. Program etkin taslağı, bölümü, seçili kaydı, CV çıktı dilini, kaç bölümün dolduğunu ve hangilerinin boş olduğunu söyler; aynı bilgi durum satırında da görünür.|" +
            "Bütün bölümlerde aynı kural geçerlidir: Enter bir adım içeri, Esc bir adım geri götürür. Tek formlu veya boş bölümlerde Enter doğrudan formu açar. Kayıt bulunan bölümlerde kayıt listesine geçer; kaydı seçip Enter’a basarak düzenleyin veya listenin sonundaki “Yeni kayıt ekle” satırında Enter’a basın. Düğmelere gitmeniz gerekmez. Listelerde Insert yeni kayıt ekler, Delete seçili kaydı siler.",
            "When the app opens, focus is in the CV sections list. Use the arrow keys to choose a section; your screen reader reads each section’s name and entry count, for example “Work experience, 3 entries”. Tab moves to the next control and Shift+Tab to the previous one. Alt opens the menu bar; use the arrow keys in menus. Esc closes dialogs.|" +
            "Buttons in the main window have underlined access keys: Alt+I Edit, Alt+D Add entry, Alt+L Delete, Alt+U Move up, Alt+N Move down. Alt+A goes to the Active draft list and Alt+S to the sections list.|" +
            "If you lose your place, press F5. The app tells you the active draft, section, selected entry, CV output language, how many sections are filled in and which are empty; the same text appears in the status bar.|" +
            "The same rule applies in every section: Enter goes one step in and Esc one step back. In sections with a single form or no entries, Enter opens the form. In sections with entries it moves to the entry list; press Enter on an entry to edit it, or on “Add a new entry” at the end of the list. You do not need the buttons. In the lists, Insert adds an entry and Delete removes the selected one."},
        {"speech", "Ekran okuyucu bildirimleri", "Screen reader announcements",
            "Program, sonucu olan her işlemi ekran okuyucunuza doğrudan söyler: kayıt eklendi, değişiklikler kaydedildi, kayıt silindi, dosya kaydedildi, arama sonucu sayısı ve panoya kopyalama gibi. Bu bildirimler NVDA, JAWS ve Windows Ekran Okuyucusu ile odak neredeyse orada okunur; durum satırını aramanız gerekmez.|" +
            "Soru soran pencereler, örneğin değişiklikleri kaydetmek isteyip istemediğiniz, açıldığı anda başlığı ve sorusuyla birlikte okunur. Düzenleme formlarının açıklaması da ilk alanla birlikte bir kez okunur.|" +
            "Bildirimleri kapatmak için Araçlar → Ayarlar’da Otomatik durum duyuruları kutusunun işaretini kaldırın. Kapalıyken kaydetme, silme ve kopyalama gibi işlemler ileti kutusuyla onaylanır; kayıt taşıma gibi küçük sonuçlar yalnızca durum satırına yazılır. Son bildirimi yeniden dinlemek için F6’ya basın.",
            "The app speaks the result of every action directly through your screen reader: entry added, changes saved, entry deleted, file saved, the number of search results, text copied, and so on. NVDA, JAWS and Windows Narrator read these announcements wherever the focus is; you do not need to find the status bar.|" +
            "Dialogs that ask a question, such as whether to save your changes, are read with their title and question as soon as they open. The description of an editing form is read once, together with its first field.|" +
            "To turn announcements off, clear Automatic status announcements under Tools → Settings. Saving, deleting, copying and similar actions are then confirmed in message boxes; minor results, such as moving an entry, appear only in the status bar. Press F6 to hear the last message again."},
        {"drafts", "Taslaklar ve CV çıktı dili", "Drafts and CV output language",
            "Dosya → Yeni taslak (Ctrl+N) boş bir CV oluşturur. Etkin taslak listesinden başka bir CV’ye geçin. Aynı CV’yi farklı bir başvuruya uyarlamak için Etkin taslağı çoğalt’ı (Ctrl+Shift+N) seçin. Taslağı yeniden adlandır (F2) yalnızca taslak adını değiştirir. Etkin taslağı sil onay ister; son taslak silinemez.|" +
            "Dosya → CV çıktı dili, bu taslağın önizleme, Word, PDF ve düz metin başlıklarının ve yapay zekâ özetinin dilini seçer. Arayüz dili değişmez, yazdığınız metin çevrilmez. Böylece Türkçe arayüzle İngilizce CV hazırlayabilirsiniz.",
            "File → New draft (Ctrl+N) creates an empty CV. Switch CVs with the Active draft list. To adapt a CV for another application, choose Duplicate active draft (Ctrl+Shift+N). Rename draft (F2) changes only the draft name. Delete active draft asks for confirmation; the last draft cannot be deleted.|" +
            "File → CV output language sets the language of headings in the preview, Word, PDF and plain text exports, and of AI summaries, for this draft. The interface language does not change and your own text is not translated, so you can write an English CV with the Turkish interface."},
        {"editing", "Bölümleri ve kayıtları düzenleme", "Editing sections and entries",
            "Kişisel bilgiler ile Özet ve beceriler bölümlerinde Enter düzenleme formunu açar. Diğer bölümlerde Enter, bölüm boşsa ilk kaydın formunu açar, doluysa kayıt listesine geçer. Tab ve Shift+Tab ile alanlar arasında gezinin. Tarih alanlarında ekran okuyucu örnek biçimi söyler, örneğin 03/2024.|" +
            "Çok satırlı alanlarda Enter yeni satır ekler. Ctrl+Enter formu hangi alanda olursanız olun kaydeder. Değişiklik yaptıktan sonra Esc’e veya İptal’e basarsanız “Değişiklikleriniz kaydedilmedi. Kaydetmek istiyor musunuz?” sorusu hemen okunur: Evet kaydeder, Hayır değişiklikleri bırakır, İptal forma döner.|" +
            "Düzen → Seçili kaydı çoğalt (Ctrl+D), benzer bir kaydı hızlıca girmek için seçili kaydın kopyasını hemen altına ekler. Yukarı taşı ve Aşağı taşı kayıtların çıktıdaki sırasını değiştirir. Sil onay ister. Düzen → Son silinen kaydı geri al (Ctrl+Z) bu oturumda etkin taslaktan silinen son kaydı geri getirir.",
            "In Personal information and Summary and skills, Enter opens the form. In other sections, Enter opens the form for the first entry, or moves to the entry list if there are entries. Use Tab and Shift+Tab to move between fields. In date fields your screen reader reads an example format, such as 03/2024.|" +
            "In multi-line fields Enter adds a new line. Ctrl+Enter saves the form from any field. If you press Esc or Cancel after making changes, the question “Your changes have not been saved. Do you want to save them?” is read at once: Yes saves, No discards the changes, Cancel returns to the form.|" +
            "Edit → Duplicate selected entry (Ctrl+D) inserts a copy of the selected entry right below it, so you can enter a similar entry quickly. Move up and Move down change the order of entries in exports. Delete asks for confirmation. Edit → Undo last entry deletion (Ctrl+Z) restores the last entry deleted from the active draft during this session."},
        {"content", "Madde işaretleri, devam eden işler ve kişisel bilgiler", "Bullets, ongoing roles and personal details",
            "Açıklama, özet ve beceri alanlarında satırı tire ve boşlukla (- ) başlatırsanız, o satır madde işaretli liste öğesi olur. Word ve PDF’te gerçek liste olarak işaretlenir; ekran okuyucu “liste, 3 öğe” gibi okur. Düz metin çıktısında satırın başına • konur.|" +
            "İş deneyimi, Eğitim ve Gönüllülük kayıtlarında “Halen devam ediyor” kutusunu işaretlerseniz bitiş tarihi yerine “Halen” yazılır. CV denetimi, kutu işaretliyken bir bitiş tarihi de girildiyse sizi uyarır.|" +
            "Kişisel bilgiler formundaki “Doğum tarihi, uyruk, askerlik ve medeni durumu çıktıda gösterme” kutusu bu dört alanı önizleme ve dışa aktarmadan çıkarır. Bilgiler taslakta kalır. Uluslararası başvurularda bu seçenek önerilir.",
            "In description, summary and skills fields, start a line with a hyphen and a space (- ) to make it a bullet. Word and PDF exports mark these lines as a real list, so your screen reader reads something like “list, 3 items”. Plain text exports start the line with •.|" +
            "In Work experience, Education and Volunteering entries, check Ongoing to show “Present” instead of an end date. CV review warns you if the box is checked and an end date is also entered.|" +
            "The “Leave date of birth, nationality, military service and marital status out of exports” box in Personal information removes these four fields from the preview and exports. The details stay in the draft. This is recommended for international applications."},
        {"find", "Arama ve CV denetimi", "Search and CV review",
            "Düzen → CV’de ara (Ctrl+F) alan adını veya yazdığınız bir metni bulur. Arama kutusunda Enter’a basın; sonuç sayısı hemen okunur ve odak sonuç listesine geçer. Sonuç yoksa odak arama kutusunda kalır. Sonucu ok tuşlarıyla seçip Enter’a basınca ilgili alan açılır.|" +
            "Araçlar → CV denetimi (F7) eksik veya hatalı olabilecek alanları listeler: boş kayıtlar, yazımı hatalı e-posta ve bağlantılar, anlaşılamayan tarihler ve sırası ters tarihler gibi. Bulgu sayısı pencere açılınca okunur. Bulgudan alana Enter ile geçin; düzenlemeyi kapatınca listeye dönersiniz.",
            "Edit → Find in CV (Ctrl+F) finds a field name or text you wrote. Press Enter in the search box; the number of results is read at once and focus moves to the results list. If nothing is found, focus stays in the search box. Select a result with the arrow keys and press Enter to open its field.|" +
            "Tools → Review CV (F7) lists fields that may be missing or wrong: empty entries, mistyped email addresses and links, dates that cannot be read and dates in the wrong order. The number of findings is read when the dialog opens. Press Enter on a finding to open its field; closing the form takes you back to the list."},
        {"compare", "İş ilanıyla karşılaştırma", "Comparing a job posting",
            "Araçlar → İş ilanını karşılaştır’ı (F9) açın, ilan metnini yapıştırın ve Karşılaştır’ı seçin. Rapor, ilandaki öne çıkan terimlerin CV’nizde geçip geçmediğini gösterir. Sözcük eşleşmesi uygunluğu veya eş anlamlıları değerlendirmez. İlan metni kaydedilmez ve hiçbir sunucuya gönderilmez. Raporu panoya kopyalayabilirsiniz.",
            "Open Tools → Compare job posting (F9), paste the posting and choose Compare. The report shows which key terms from the posting appear in your CV. Word matching does not judge suitability or synonyms. The posting is not saved or sent to any server. You can copy the report to the clipboard."},
        {"ai", "Yapay zekâ ile profesyonel özet", "Professional summaries with AI",
            "Araçlar → Ayarlar → Yapay zekâ sağlayıcıları bölümünde kendi OpenAI veya Gemini API anahtarınızı ekleyin. Anahtarlar Windows hesabınıza bağlı olarak şifrelenir ve CV yedeklerine girmez. Kayıtlı anahtarlar açılamazsa program bunları sıfırlamayı önerir.|" +
            "Araçlar → Yapay zekâ ile özet öner (Ctrl+G) gönderilecek metni gösterir; inceleyin ve kişisel bilgileri çıkarın. Gönder seçilen sağlayıcıya istek yapar ve ücretli olabilir. Beklerken Esc isteği iptal eder. Öneri CV çıktı dilinde hazırlanır. Metni doğrulayıp düzenleyin; Uygula etkin taslağın profesyonel özetini değiştirir.",
            "Add your own OpenAI or Gemini API key under Tools → Settings → AI providers. Keys are encrypted for your Windows account and never included in CV backups. If saved keys cannot be opened, the app offers to reset them.|" +
            "Tools → Suggest summary with AI (Ctrl+G) shows the text that will be sent; review it and remove personal details. Send makes a request to the chosen provider and may incur charges. While waiting, Esc cancels the request. The suggestion is written in the CV output language. Check and edit it; Apply replaces the active draft’s professional summary."},
        {"export", "Önizleme ve dışa aktarma", "Preview and export",
            "Görünüm → Düz metin önizlemesi (F4) CV’yi okunabilir bir pencerede açar; Tüm metni kopyala CV’yi panoya alır. Dosya menüsünden Word (Ctrl+Shift+W), PDF (Ctrl+Shift+P) veya düz metin (Ctrl+S) seçin. Dosya adı CV sahibinin adıyla önerilir. Kaydettikten sonra dosyayı hemen açmayı seçebilirsiniz.|" +
            "Word çıktısında ad Başlık, bölümler Başlık 1, iş, eğitim ve proje kayıtları Başlık 2’dir; madde işaretleri gerçek listedir. Belge başlığı ve dili de dosyaya yazılır. PDF çıktısı etiketlidir: başlıklar, listeler, yer imleri, belge dili ve seçilebilir metin içerir. Başlıklar arasında gezinmek için ekran okuyucunuzun başlık komutunu kullanın.",
            "View → Plain text preview (F4) opens the CV in a readable window; Copy all text copies it to the clipboard. From File, choose Word (Ctrl+Shift+W), PDF (Ctrl+Shift+P) or plain text (Ctrl+S). The file name suggests the CV owner’s name. After saving you can open the file right away.|" +
            "In Word, the name uses the Title style, sections Heading 1, and jobs, schools and projects Heading 2; bullets are real lists. The document title and language are saved in the file. PDF exports are tagged: they include headings, lists, bookmarks, the document language and selectable text. Use your screen reader’s heading command to move between headings."},
        {"data", "Yedekleme ve yerel veriler", "Backups and local data",
            "Dosya → JSON yedekle (Ctrl+Shift+S) etkin taslağın düzenlenebilir bir yedeğini alır. JSON içe aktar (Ctrl+O) yedekleri ve eski Electron sürümünden dışa aktarılan dosyaları ayrı taslak olarak açar. Yeniden kurulumda arşivlenen ve adı taslaklar-onceki ile başlayan dosyayı da içe aktarabilirsiniz; içindeki tüm taslaklar eklenir.|" +
            "Program her kayıtta taslak dosyasının bir önceki hâlini yedekler. Dosya bozulursa açılışta yedeği geri yüklemeyi önerir; bozuk dosya silinmez, ayrı bir adla saklanır.|" +
            "Kurulu sürüm verileri Windows kullanıcı profilinizde, taşınabilir sürüm kendi Data klasöründe saklar. Veri klasörünün yeri Yardım → Hakkında penceresinde yazar. CV’ler kişisel bilgi içerir; yedeklerinizi güvenli bir yerde tutun.",
            "File → Back up as JSON (Ctrl+Shift+S) saves an editable backup of the active draft. Import JSON (Ctrl+O) opens backups, including files exported from the earlier Electron version, as separate drafts. You can also import a file whose name starts with taslaklar-onceki, archived during reinstallation; all of its drafts are added.|" +
            "Every save keeps the previous version of the draft file. If the file is damaged, the app offers to restore that backup at startup; the damaged file is kept under another name, not deleted.|" +
            "The installed edition stores data in your Windows user profile; the portable edition uses its own Data folder. Help → About shows the data folder. CVs contain personal information, so keep your backups somewhere safe."},
        {"settings", "Görünüm, bildirimler ve kısayollar", "Appearance, announcements and shortcuts",
            "Araçlar → Ayarlar’dan (Ctrl+Virgül) yazı boyutunu, uygulama dilini ve otomatik durum duyurularını seçin. Program Windows sistem renklerini ve yüksek karşıtlık temasını izler. Dili değiştirdikten sonra programı yeniden açın.|" +
            "Yardım → Klavye kısayolları her komutu, kısayolunu ve bulunduğu menüyü listeler. Bir komut seçip kısayol alanına örneğin Ctrl+Shift+P yazın ve Enter’a basın; değişiklik hemen okunur. Kısayolu kaldırmak için alanı boş bırakın. Alt ile harf tuşları menü ve düğmeler için, Ctrl+A, C, V, X ve Y metin düzenleme için ayrılmıştır. Varsayılanlara dön tüm tuşları hazırlar; Kaydet ile uygulanır.",
            "Under Tools → Settings (Ctrl+Comma) choose the text size, app language and automatic status announcements. The app follows Windows system colors and high contrast themes. Reopen the app after changing its language.|" +
            "Help → Keyboard shortcuts lists every command with its shortcut and menu. Choose a command, type a shortcut such as Ctrl+Shift+P in the shortcut field and press Enter; the change is read at once. Leave the field blank to remove a shortcut. Alt with a letter is reserved for menus and buttons, and Ctrl+A, C, V, X and Y for text editing. Restore defaults prepares the default keys; Save applies them."},
        {"support", "Geri bildirim, güncellemeler ve sürümler", "Feedback, updates and versions",
            "Yardım → Geri bildirim formunda adınızı ve sorununuzu veya önerinizi yazın. E-posta taslağı aç, posta programınızda geliştiriciye bir ileti hazırlar; inceleyip gönderin. Hata bildirirken Yardım → Hakkında’daki Bilgileri kopyala düğmesiyle sürüm ve sistem bilgilerini iletiye ekleyin.|" +
            "Yardım → Güncellemeleri denetle, kullandığınız paket türüne uygun yeni sürümü arar. İndirilen dosyanın SHA-256 özeti doğrulanır. Kurulu sürümde program kurulumu hemen başlatmayı önerir; taslaklarınız korunur. Taşınabilir sürümde programı kapatıp ZIP’i aynı klasöre çıkarın ve Data klasörünü silmeyin.|" +
            "Sürümler yıl ve ay ile numaralanır: 2026.12, Aralık 2026 sürümüdür. Aynı ay içindeki düzeltmeler 2026.12.1 gibi numaralanır.",
            "In Help → Feedback, enter your name and your issue or suggestion. Open email draft prepares a message to the developer in your email app; review it and send it. When reporting a problem, use Copy details in Help → About to add version and system details to the message.|" +
            "Help → Check for updates looks for a newer release for your package type. The downloaded file’s SHA-256 digest is verified. The installed edition offers to start setup right away; your drafts are kept. For the portable edition, close the app, extract the ZIP into the same folder and keep the Data folder.|" +
            "Releases are numbered by year and month: 2026.12 is the December 2026 release. Fixes in the same month are numbered like 2026.12.1."}
    };

    // Keys that are not menu commands. Each row: Turkish key, Turkish action, English key, English action.
    private static readonly string[,] FixedKeys = {
        {"Ctrl+Enter", "Düzenleme formunu her alandan kaydet", "Ctrl+Enter", "Save the editing form from any field"},
        {"Enter", "Listelerde bir adım ilerle: bölümden kayıtlara, kayıttan forma; çok satırlı alanda yeni satır", "Enter", "Go one step in: from a section to its entries, from an entry to its form; new line in a multi-line field"},
        {"Esc", "Kayıt listesinden bölümlere dön. Pencereyi kapat; kaydedilmemiş değişiklik varsa kaydetmek isteyip istemediğinizi sor; metin gönderen pencerelerde kapatmadan önce sor", "Esc", "Go back from the entries to the sections. Close a dialog; asks whether to save unsaved changes, or asks before closing in dialogs that send text"},
        {"Insert", "Bölüm veya kayıt listesinde yeni kayıt ekle", "Insert", "Add an entry from the section or entry list"},
        {"Delete", "Kayıt listesinde seçili kaydı sil", "Delete", "Delete the selected entry in the entry list"},
        {"Tab, Shift+Tab", "Sonraki veya önceki denetim", "Tab, Shift+Tab", "Next or previous control"},
        {"Alt", "Menü çubuğu", "Alt", "Menu bar"},
        {"Alt+E", "Etkin taslak listesi", "Alt+A", "Active draft list"},
        {"Alt+B", "CV bölümleri listesi", "Alt+S", "CV sections list"},
        {"Alt+N", "Düzenle düğmesi", "Alt+I", "Edit button"},
        {"Alt+K", "Kayıt ekle düğmesi", "Alt+D", "Add entry button"},
        {"Alt+S", "Sil düğmesi", "Alt+L", "Delete button"},
        {"Alt+R, Alt+Ğ", "Kaydı yukarı veya aşağı taşı", "Alt+U, Alt+N", "Move the entry up or down"}
    };

    public static string Render(IEnumerable<ShortcutCommand> commands)
    {
        string title = L.T("Öz Geçmiş Asistanı kullanım kılavuzu", "CV Assistant user guide");
        string shortcuts = L.T("Klavye kısayolları", "Keyboard shortcuts");
        var html = new StringBuilder();
        html.Append("<!doctype html><html lang=\"").Append(L.Language).Append("\"><head><meta charset=\"utf-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>").Append(E(title)).Append("</title>")
            .Append("<style>:root{color-scheme:light dark}body{font:1.05rem/1.6 system-ui,sans-serif;margin:0 auto;padding:1.5rem;max-width:50rem}")
            .Append("h1,h2,h3{line-height:1.2}h2{margin-top:2rem}a:focus-visible{outline:3px solid currentColor;outline-offset:3px}")
            .Append("table{border-collapse:collapse;width:100%;margin-bottom:1.5rem}caption{text-align:left;font-weight:bold;padding:.4rem 0}th,td{border:1px solid;padding:.4rem;text-align:left}</style></head><body>")
            .Append("<a href=\"#guide\">").Append(E(L.T("Kılavuza geç", "Skip to guide"))).Append("</a>")
            .Append("<header><h1>").Append(E(title)).Append("</h1><p>")
            .Append(E(string.Format(L.T("Sürüm {0} · {1}", "Version {0} · {1}"), AppInfo.DisplayVersion, AppInfo.Copyright)))
            .Append("</p></header><nav aria-labelledby=\"topics\"><h2 id=\"topics\">")
            .Append(E(L.T("İçindekiler", "Contents"))).Append("</h2><ul>");
        for (int i = 0; i < Topics.GetLength(0); i++)
            html.Append("<li><a href=\"#").Append(Topics[i, 0]).Append("\">").Append(E(L.T(Topics[i, 1], Topics[i, 2]))).Append("</a></li>");
        html.Append("<li><a href=\"#shortcuts\">").Append(E(shortcuts)).Append("</a></li></ul></nav><main id=\"guide\" tabindex=\"-1\">");
        for (int i = 0; i < Topics.GetLength(0); i++)
        {
            html.Append("<section><h2 id=\"").Append(Topics[i, 0]).Append("\">").Append(E(L.T(Topics[i, 1], Topics[i, 2]))).Append("</h2>");
            foreach (string paragraph in L.T(Topics[i, 3], Topics[i, 4]).Split('|'))
                html.Append("<p>").Append(E(paragraph)).Append("</p>");
            html.Append("</section>");
        }

        // Menu commands come from the live command list, so custom shortcuts appear as the user set them.
        html.Append("<section><h2 id=\"shortcuts\">").Append(E(shortcuts)).Append("</h2><p>")
            .Append(E(L.T("Menü kısayollarını Yardım → Klavye kısayolları penceresinden değiştirebilirsiniz. Bu tablo, kılavuzu açtığınız andaki tuşları gösterir.",
                "You can change menu shortcuts in Help → Keyboard shortcuts. This table shows the keys in use when you opened the guide.")))
            .Append("</p><table><caption>").Append(E(L.T("Menü komutları", "Menu commands")))
            .Append("</caption><thead><tr><th scope=\"col\">").Append(E(L.T("Komut", "Command")))
            .Append("</th><th scope=\"col\">").Append(E(L.T("Menü", "Menu")))
            .Append("</th><th scope=\"col\">").Append(E(L.T("Kısayol", "Shortcut"))).Append("</th></tr></thead><tbody>");
        foreach (var command in commands)
        {
            string keys = Shortcuts.Format(command.Item.ShortcutKeys);
            html.Append("<tr><th scope=\"row\">").Append(E(command.Name)).Append("</th><td>").Append(E(command.Menu)).Append("</td><td>")
                .Append(E(keys.Length == 0 ? L.T("Atanmamış", "Unassigned") : keys)).Append("</td></tr>");
        }
        html.Append("</tbody></table><table><caption>").Append(E(L.T("Pencerelerde ve listelerde kullanılan tuşlar", "Keys in windows and lists")))
            .Append("</caption><thead><tr><th scope=\"col\">").Append(E(L.T("Tuş", "Key")))
            .Append("</th><th scope=\"col\">").Append(E(L.T("İşlev", "Action"))).Append("</th></tr></thead><tbody>");
        for (int i = 0; i < FixedKeys.GetLength(0); i++)
            html.Append("<tr><th scope=\"row\">").Append(E(L.T(FixedKeys[i, 0], FixedKeys[i, 2]))).Append("</th><td>")
                .Append(E(L.T(FixedKeys[i, 1], FixedKeys[i, 3]))).Append("</td></tr>");
        return html.Append("</tbody></table></section></main></body></html>").ToString();
    }

    private static string E(string text) { return WebUtility.HtmlEncode(text); }
}
