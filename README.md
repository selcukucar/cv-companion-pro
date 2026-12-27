# Öz Geçmiş Asistanı · CV Assistant

Ekran okuyucu kullanıcıları için erişilebilir öz geçmiş hazırlama programı. Geliştirici: Selçuk Uçar. Güncel sürüm: 2026.12.1.

[Windows sürümünü indir](https://github.com/selcukucar/cv-companion-pro/releases/latest) · [Electron arşivi](https://github.com/selcukucar/cv-companion-pro/tree/archive/electron-v4)

Windows 10 ve 11 ana hedeflerdir. 32 ve 64 bit Windows için AnyCPU olarak derlenir. Çalıştırmak için .NET Framework 4.8 veya üzeri gerekir. Windows 10 22H2 ve Windows 11 bu gereksinimi kutudan karşılar. Kurulum paketi gereken sürüm eksikse Microsoft indirme sayfasını açmayı teklif eder. Portable ZIP içinde de aynı sayfanın bağlantısı var.

- Kurulum EXE’si kullanıcı hesabına yüklenir ve Başlat menüsüne bir kısayol ekler. Kurulu sürüm üzerine yapılan güncelleme mevcut taslakları korur. İlk kurulum veya kaldırıp yeniden kurma sırasında önceki yerel taslaklar Windows profilinde taslaklar-onceki-*.json adıyla arşivlenir ve uygulama boş bir taslakla açılır.
- Portable ZIP’i yazılabilir bir klasöre çıkarın. OzgecmisAsistani.exe dosyasını bu klasörde açın. Taslaklar, ayarlar ve kısayollar Data klasöründe saklanır. Önceki sürümden bir taslağı taşımak için JSON yedeğini içe aktarabilirsiniz. API anahtarları Windows kullanıcı hesabında kalır. Başkalarıyla paylaşırken Releases sayfasındaki orijinal ZIP dosyasını kullanın. Kullanılmış Data klasöründe kişisel bilgiler bulunabilir.


Türkçe ve İngilizce arayüz ve çıktı başlıkları desteklenir. Arayüz dilini Ayarlar’dan seçip programı yeniden açın. Her taslağın çıktı dilini Dosya → CV çıktı dili ile ayrıca seçebilirsiniz; Türkçe arayüzle İngilizce CV hazırlanabilir. CV alanlarına yazdığınız metin korunur.

[Microsoft .NET Framework 4.8 çalışma zamanı](https://dotnet.microsoft.com/download/dotnet-framework/net48)

## Klavye ile kullanım

- Kaydetme, kayıt ekleme, dışa aktarma, arama ve denetim sonuçları ekran okuyucuya doğrudan söylenir (UI Automation bildirimleri). Soru soran pencereler açıldıkları anda okunur. Ayarlar’daki Otomatik durum duyuruları kutusu bunu kapatır; o zaman kaydetme ve silme gibi işlemler ileti kutusuyla onaylanır.
- F5 (Neredeyim?) etkin taslağı, bölümü, seçili kaydı, çıktı dilini ve hangi bölümlerin boş olduğunu söyler.
- F1 çevrimdışı HTML kullanım kılavuzunu varsayılan tarayıcıda açar. İçindekiler bağlantılarıyla veya ekran okuyucunuzun başlık gezinmesiyle konu seçebilirsiniz.
- Yardım → Klavye kısayolları bölümünden komutların etkin tuşlarını görün, değiştirin veya varsayılana döndürün.
- Ctrl+Virgül ile yazı boyutu ve durum duyurusu ayarlarını açın. Ayarlar kullanıcı profilinde taslaklardan ayrı saklanır. Renkler Windows’un sistem ayarlarını izler.
- F3 bölüm listesine gider. Ok tuşlarıyla bölüm seçin. Enter her bölümde bir adım ilerletir, Esc geri götürür: tek formlu veya boş bölümde formu açar, kayıt bulunan bölümde kayıt listesine geçer. Listenin sonundaki “Yeni kayıt ekle” satırı yeni kayıt açar. Insert yeni kayıt ekler, Delete seçili kaydı siler.
- Bölüm listesi her bölümün kayıt sayısını da okur, örneğin “İş deneyimi, 3 kayıt”.
- Tab ve Shift+Tab, alanlar ve düğmeler arasında dolaşır. Kaydet ile değişiklikler yerel taslağa yazılır. Çok satırlı alanlarda Ctrl+Enter formu kaydeder. Değişiklik yaptıktan sonra Esc’e basarsanız kaydetmek isteyip istemediğiniz sorulur.
- F4 düz metin önizlemesini açar. Tüm metni kopyala düğmesiyle CV’yi panoya alabilirsiniz.
- Ctrl+F ile CV’de bir alanı veya yazdığınız metni arayın. Sonuçları ok tuşlarıyla seçip Enter ile ilgili alanı açın.
- F7, etkin taslağın içerik ve çıktı erişilebilirliği denetimini açar. Ok tuşlarıyla bulguyu seçin ve Enter ile ilgili alanı açın. Düzenleme penceresi kapanınca denetim sonuçları yenilenir. Esc ile denetimi kapatabilirsiniz.
- F9, ilan metnindeki terimleri etkin CV ile çevrimdışı karşılaştırır. İlan kaydedilmez. Sonuçlar sözcük eşleşmelerini gösterir.
- Ctrl+N yeni taslak oluşturur. Etkin taslak açılır kutusuyla taslak değiştirin.
- Ctrl+Shift+N etkin taslağın düzenlenebilir bir kopyasını oluşturur.
- Ctrl+D seçili kaydın kopyasını hemen altına ekler.
- Ctrl+Z, bu oturumda etkin taslaktan son silinen kaydı geri getirir.
- F6 son işlem durumunu açar.
- Dosya → Etkin taslağı sil, onay aldıktan sonra taslağı kaldırır.
- Ctrl+O bir JSON yedeğini (eski Electron yedekleri dahil) ayrı bir taslak olarak açar. Yeniden kurulumda arşivlenen taslaklar-onceki-*.json dosyasındaki tüm taslaklar da bu komutla geri getirilir.
- Ctrl+S düz metin çıktısı ve Ctrl+Shift+S JSON yedeği oluşturur.
- Ctrl+Shift+W Word belgesi (.docx) oluşturur. Bölümler Başlık 1, iş ve eğitim gibi kayıtlar Başlık 2 olarak Word gezinti bölmesinde görünür.
- Ctrl+Shift+P, seçilebilir metin, yer imleri, başlık ve liste etiketleri içeren A4 PDF oluşturur. PDF doğrudan uygulama tarafından üretilir.

Kurulu sürümde taslaklar `%LOCALAPPDATA%\OzgecmisAsistaniDesktop\taslaklar.json` içinde saklanır. Her kayıtta önceki sürüm `taslaklar.json.bak` olarak tutulur; dosya bozulursa program açılışta yedeği geri yüklemeyi önerir. Yedeklerde kişisel bilgiler bulunabilir. Eski yedekten gelen fotoğraf JSON içinde korunur.
Açıklama, özet ve beceri alanlarında satırı `- ` ile başlatmak Word ve PDF’te gerçek madde işaretli liste oluşturur. İş, eğitim ve gönüllülük kayıtlarındaki Halen devam ediyor kutusu bitiş tarihi yerine Halen yazdırır. Kişisel bilgilerdeki bir kutu doğum tarihi, uyruk, askerlik ve medeni durumu çıktıdan çıkarır.

PDF içe aktarma, fotoğraf düzenleme ve ATS analizi bu önizlemenin kapsamı dışındadır.

## İsteğe bağlı yapay zekâ özet önerisi

Ctrl+G ile gönderilecek metni açın. Varsayılan metin unvan ve becerilerden oluşur. Ayarlar → Yapay zekâ sağlayıcıları bölümüne OpenAI veya Gemini anahtarınızı ekleyin. Düzenleyebileceğiniz bu metin yalnızca seçtiğiniz sağlayıcıya gönderilir. Anahtarlar Windows kullanıcı hesabına bağlı DPAPI ile şifrelenir ve CV yedeğine eklenmez. API kullanımı ücretli olabilir. Öneriyi inceleyip Uygula’yı seçtiğinizde etkin taslağın profesyonel özeti değişir.

Sağlayıcınızın kullanım ve veri işleme koşulları uygulanır. [Gemini API koşulları](https://ai.google.dev/gemini-api/terms) · [OpenAI API veri denetimleri](https://developers.openai.com/api/docs/guides/your-data)

## Geri bildirim ve güncelleme

Yardım → Geri bildirim, ad, soyad ve sorun veya öneri alanlarını açar. E-posta taslağı aç düğmesi, info@selcukucar.com adresine bir taslak hazırlar. Mesajı e-posta uygulamanızda gönderirsiniz. Yardım → Güncellemeleri denetle, desktop-v ile başlayan sürümleri arar. Yayımlanmış paketin SHA-256 özeti GitHub verisinde varsa paketi seçtiğiniz konuma indirebilir. Kurulu sürümde indirme bitince kurulum doğrudan başlatılabilir. Portable sürümü güncellerken uygulamayı kapatıp ZIP’i aynı klasöre çıkarın ve Data klasörünü saklayın.

## Sürüm numaraları ve yayın
Sürümler yıl ve ay ile numaralanır: 2026.12 Aralık 2026 sürümüdür, aynı aydaki düzeltmeler 2026.12.1 gibi numaralanır. Etiketler `desktop-v2026.12.0` biçimindedir. Yeni sürüm için `AppInfo.cs` içindeki `AssemblyVersion` değerini artırın, `release-notes/<sürüm>.md` dosyasını ekleyin ve Actions sekmesinde **Publish Windows release** iş akışını ana dalda çalıştırın. Denetim Masası’nda program yayıncı Selçuk Uçar ile görünür. Simge `tools/MakeIcon.cs` ile üretilir.

## Kaynak koddan derleme

Kaynak arşivini çıkarın ve Windows PowerShell veya PowerShell 7 içinde `.\Build.ps1` çalıştırın. Duman testlerini `.\Test.ps1` ile çalıştırın. İlk derleme sabitlenmiş bağımlılıkları NuGet üzerinden indirir. Program ve bağımlılıkları build klasörüne çıkar. Kurulum ve portable paketleri için `.\Package.ps1 -InnoCompiler "C:\yol\ISCC.exe"` kullanın. PDFsharp MIT lisansı pakette yer alır.

CV alanları ve JSON yapısı, [Öz Geçmiş Asistanı Electron 4.1](https://github.com/selcukucar/cv-companion-pro/tree/archive/electron-v4/electron-app) kaynak kodundan uyarlanmıştır.