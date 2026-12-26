# Değişiklikler

Bu dosya, CHANGELOG.md dosyasının (İngilizce asıl metin) aynı sürüm başlıklarını kullanan çevirisidir.

## v1.14.175-beta.1 (2026-12-26)

### VFX (beta)
- Düzenleyicide parçacık efektleri oluşturun ve bunları canlı olarak önizleyin.
- VFX efektlerini animasyonlara ekleyin ve piksel kareleri veya motor parçacıkları olarak Unity ya da Godot’a aktarın.

### Bilinen hatalar
- VFX dışa aktarılırken hata oluşabilir.

## v1.14.174 (2026-12-24)

### Ağır efektler artık uygulamayı dondurmuyor
- Yavaş bir efekt (ör. betik efekti) eklemek ya da değerlerini değiştirmek artık uygulamayı yanıt vermez hâle getirmiyor; kaydedilmemiş belgenin dosya listesindeki küçük resmi bir iş parçacığında oluşturuluyor.
- Bir kare hesaplanırken zaman çizelgesindeki efekt çubuğunda o karenin bölümü kararır ve ilerledikçe soldan dolar.
- Kaydetme ve dışa aktarma ekranında **İptal** düğmesi (veya Esc) var. İptal edilen kaydetme önceki dosyayı olduğu gibi bırakır ve belge değiştirilmiş olarak kalır.
- Kaydederken düzenleyicinin zaten hesapladığı ilk kare dosya küçük resmi olarak kullanılır, böylece ağır efektler ikinci kez hesaplanmaz.
- Ağır ama biten bir betik efekti (ör. büyük, tamamen dolu bir tuvalde Girdap çizgileri) artık çok fazla deyim çalıştırdığı için yarıda durdurulmuyor: ilerleme gösteren ve iptal edilebilen tuval, kaydetme ve dışa aktarma hesaplamaları 10 kat daha fazla deyime izin verir.

### Performans ayarları: bellek, paralel hesaplama ve disk önbelleği
- Tercihler'de yeni bir **Performans** sekmesi var. Hiçbir seçenek ortaya çıkan görüntüleri değiştirmez.
- **Büyük dizileri yeniden kullan ve kullanılmayan belleği geri ver**: betik efektleri her karede yeni büyük sayı dizileri ayırmak yerine eskilerini yeniden kullanır ve hesaplama 2 saniye durduğunda uygulama kullanılmayan belleği sisteme geri verir.
- **Paralel hesaplama** aynı anda kaç kare ve küçük resim hesaplanacağını belirler. Otomatik artık belleğe de bakar (her 2 GB için bir iş), böylece belleği az olan bilgisayarlar belleği tükenmek yerine aynı anda daha az hesaplar.
- **Disk önbelleği**, bellek bütçesine artık sığmayan kareleri geçici klasörde tutar ve yeniden hesaplamak yerine geri okur. En büyük boyutu ve temizleme düğmesi vardır, uygulama kapanınca silinir.

### Diğer düzeltmeler ve iyileştirmeler
- Gpixel döneminden kalma Windows kurulumlarında tarayıcı, Chickxel bağlantıları için "Gpixel" açılsın mı diye soruyordu; artık Chickxel yazıyor.

## v1.14.173 (2026-12-24)

### Fırça motorları, birikme, karışım modları ve giriş eğrileri
- Fırçaların artık bir **Motor**'u var: Damga, Kıl (kuruyan kıllar), Şerit (kesintisiz yassı uç), Eskiz (yakın noktalara ek çizgiler) ve Parçacık (sıçrayıp düşen kıvılcımlar).
- **Birikme** üst üste gelen yerleri akış miktarınca koyulaştırır, **Airbrush** kalem dururken de püskürtmeye devam eder. Her fırça bir karışım modu (Çarp, Ekran, Bindirme, Ekle, Koyulaştır, Açıklaştır, Arkaya, Renk) kullanabilir ve **Boya karıştırma** alttaki rengi sürükler.
- Desenler ölçeklenebilir, döndürülebilir ve tersine çevrilebilir (döndürülmüş çizgiler tarama olur) ya da bir resimden gelebilir. Bir fırça birkaç şekli sırayla veya rastgele basabilir; **Çift fırça** yalnızca ikinci damganın çakıştığı yere boyar ya da orayı keser.
- **Giriş bağlantıları** basınç, hız, mesafe, solma, çizgi yönü, rastgele, kalem eğimi veya kalem dönüşünü bir eğriyle boyut, opaklık, akış, açı, yuvarlaklık, saçılma, ton, doygunluk, parlaklık veya ikincil renge bağlar. Büyük düzenlemek için küçük eğriye tıklayın.
- Bu ayarları kullanan fırça paketleri uygulamanın 1.14.173 veya sonraki sürümünü ister.

### Fırça yapay zekası ve web sitesinden alınmış sayılan varsayılan fırçalar
- Atölye › **Fırçalar** sayfasında bir **AI** paneli var: istediğiniz fırçayı anlatın, yapay zeka değerlerini ayarlayıp örnek çizgilere bakarak inceltir.
- Yedi varsayılan fırça artık web sitesinden alınanlar gibi resmi alınmış fırçalardır (küre simgesi) ve güncellenebilir. Önceki sürümlerden kalan değiştirilmemiş varsayılan fırçaların yerini alırlar; varlık yöneticisindeki **Varsayılan fırçaları geri yükle** silinenleri geri getirir.
- Web sitesinde yeni motorları kullanan 21 yeni resmi fırça var: kuru kıl, mürekkep şeridi, eskiz kalemi, kıvılcımlar, suluboya yıkama, düşen yapraklar, çayır, tarama, çizgi roman tramı ve daha fazlası.

### Atölye listelerinde sağ tık menüleri
- Atölye'deki fırça, fırça şekli, şekil kalemi seti ve gradyan listelerinde ve bir seti tuvalde düzenlerken yandaki set listesinde sağ tık menüsü var.
- Araçta kullan, yeniden adlandır, çoğalt, dışa aktar, yayımla, varlıklarıma kopyala, web sitesi varlıkları için **En son sürüme güncelle**, varlık yöneticisinde göster ve sil.
- Atölye'de gradyan, fırça şekli veya set değiştirirken artık yapmadığınız değişiklikleri kaydetmek isteyip istemediğiniz sorulmuyor.

## v1.14.172 (2026-12-22)

### Atölye: fırçalar, şekil kalemi setleri ve gradyanlar
- **AI Atölyesi** sekmesi artık **Atölye**; içinde **Efektler**, **Fırça şekilleri**, **Fırçalar**, **Şekil kalemi** ve **Gradyanlar** sayfaları var.
- **Fırçalar**: fırça seçip düzenleyin ve deneme alanında deneyin (baskı ve hız sayılır). Yeniden adlandırma, dışa aktarma ve yayımlama da burada; değişiklikler hemen kaydedilir.
- **Şekil kalemi**: tuvalden, seçimden, hücreden veya PNG'lerden set yapın, şekillerin sırasını değiştirin ya da silin, çizgi önizlemesine bakın, araçta kullanın veya yayımlayın.
- **Gradyanlar**: renk ve opaklık duraklarını, enterpolasyonu, renk uzayını ve titrekliği şerit ve piksel örneklerine bakarak düzenleyin; sonra kaydedin, Gradyan aracında kullanın veya yayımlayın.
- Yeni bir şeyi ilk kez kaydedince o sayfanın yayımla düğmesi bir kez parlayarak yayımlamayı önerir. Fırça aracında **Fırça yap…**, özel şekil satırında **Fırça şekli yap…** düğmesi Atölye'yi açar.

### Diğer düzeltmeler ve iyileştirmeler
- Sistem dosya seçme penceresini açamazsa artık hiçbir şey olmaması yerine nedeni gösterilir (Linux'ta masaüstü portalı ipucuyla birlikte).

## v1.14.171 (2026-12-22)

### Başı ve sonu inceltme kapatılabilir
- Fırça aracının Dinamik grubunda **Başı ve sonu incelt** kutusu var. Kapatınca kalınlık yalnızca baskı ve hıza göre değişir; sert bastırarak kaldırınca uç kalın kalır.
- Yeniden açınca son inceltme uzunlukları geri gelir.

### Alınan varlıklar değiştirilmeden dışa aktarılamaz
- Web sitesinden ya da paket dosyasından alınan efektler, gradyanlar, damga kalemi setleri ve fırçalar değiştirilmeden dışa aktarılamaz; yalnızca adı değiştirilmiş kopyalar da öyle. Değiştirdikten sonra kendinizinki olarak dışa aktarabilirsiniz.
- Birden çok varlık dışa aktarılırken değiştirilmemiş alınanlar dışarıda bırakılır ve kaç tane olduğu bildirilir.

### AI sohbeti web sitesindeki efekt ve fırçaları bulup kullanır
- **Web sitesinde varlık bul** açıkken (AI çizim ayarlarındaki kullanılabilir araçlar, varsayılan olarak açık), AI isteğe uyan bir site efekti ya da fırçası arar ve giriş alanının üstünde bir kart gösterir: önizleme, neden uyduğu, **İndir** / **Hayır, teşekkürler** ve **Web sitesinde gör**.
- İndirirseniz AI onunla çizer (efekti ekler ya da fırçayla çizgi boyar). Bu indirmeler de varlığın indirme ve görüntülenme sayısına eklenir.
- Bitince **Varlığı beğendiniz mi?** kartı çıkar; **Beğen** sitedeki varlığı beğenir (giriş gerekir).
- AI artık sizin fırçalarınızla da boyayabilir (Fırça aracıyla aynı motor).

### Gradyan aracında şekiller, bantlar, bloklar ve kirli gradyanlar
- Gradyan aracının yeni grupları var: **Şekil** (doğrusal, yansıtılmış, radyal, elmas, kare, açı; tekrar, aynalı tekrar, renkleri ters çevir), **Bantlar ve bloklar** (keskin renk basamakları; kare blok başına bir renk), **Kirli** (güç, leke boyutu, tanecik/bulut/çizik stili, yeni desen düğmeli tohum) ve **Nereye boyanacak**.
- **Nereye boyanacak** dolguyu sürüklenen dikdörtgenle sınırlar, saydam alanları korur (yalnızca var olan çizimin üstüne boyar, opaklığını korur) ve çizimin yerine geçmek yerine üstüne karıştırır.
- **Tüm efektleri kapat** düz doğrusal gradyana döner.

### Özel fırça şekilleri
- Kalem'in Fırça grubu (gradyan kalemi, açma/yakma, titreklik, renk değiştirme fırçası ve şekil dış hatları da kullanır; Silgi hariç) ve Fırça aracının Uç grubu dördüncü bir şekil aldı: **Özel**. Altından bir resim şekli seçin, fırça o şekli fırça boyutunda basar. **Saydamlığı kullan** yarı saydam kısımların daha açık mı yoksa tam mı boyanacağını belirler.
- **Şekil yap** seçimi, geçerli hücreyi ya da bir PNG dosyasını kendi şeklinize çevirir (kenar başına en fazla 64 px); diğer varlıklar gibi **Şekilleri yönet…** (Varlık Yöneticisi › Fırçalar) üzerinden yayımlayın.
- Web sitesinde 12 resmî şekille yeni bir fırça şekilleri sekmesi var. Özel şekil kullanan bir fırça paylaşılınca şekli de yanında götürür.
- 12 varsayılan şekil hazır gelir: yıldız, kalp, yaprak, ot öbeği, sıçrama, yumuşak bulut, pırıltı, kıllar, tebeşir tanesi, halka, yağmur damlası ve kar tanesi. Önizleme şeklin yanında onunla çizilmiş kesintisiz yatay, dalgalı ve dikey çizgileri gösterir.

### AI Atölyesi: fırça şekilleri
- **Efekt Oluşturucu** sekmesi artık **AI Atölyesi**; içinde **Efektler** ve **Fırça şekilleri** sayfaları var.
- **Fırça şekilleri** sayfasında piksel piksel özel şekil çizin (sol tuş boyar, sağ tuş siler, yarı saydam pikseller için Opaklık, kenar başına en fazla 64 px). Açık çizimin hücresinden başlayın ya da düzenlemek için alınmış veya kaydedilmiş bir şekil seçin.
- AI paneline "küçük bir akçaağaç yaprağı" gibi bir şey isteyin; AI şekli çizer ve örnek bir çizgiye bakarak düzeltir. Geri al önceki şekli getirir.
- **Kaydet** şekli Kalem ve Fırça'nın özel şekil listesine ekler; **Kalemde kullan** hemen uygular, **Yayımla…** web sitesine yükler.

## v1.14.170 (2026-12-22)

### Özel fırçalarla Fırça aracı
- Yeni **Fırça** aracı (Kalem yuvasında) ayarladığınız fırçalarla boyar: uç şekli, boyut, aralık ve doku (rastgele sprey noktaları ya da sabit Bayer deseni), opaklık ve yumuşak kenar.
- Fırçalar çizginin başında ve sonunda incelebilir, kalem basıncıyla boyut ve opaklığı, hızla boyutu değiştirebilir; konum, boyut, ton, doygunluk ve parlaklığı oynatabilir. Renk ana renk, ikincil renk, ikisinden rastgele biri ya da çizgi boyunca değişen olabilir.
- Altı başlangıç fırçası gelir. **Fırçaları yönet…** Varlık Yöneticisi'nin yeni Fırçalar süzgecini açar; orada fırça oluşturur, çoğaltır, yeniden adlandırır, içe ve dışa aktarır (`.chickxel-brush`) ve **Çevrimiçi yayınla** ile paylaşırsınız.
- Web sitesinin varlık mağazasında 26 resmi fırçalı bir Fırçalar sekmesi var (altı başlangıç fırçası ile çizim kalemi, keçeli kalem, tebeşir, kömür kalem, hava fırçası, dither, saçma fırçaları ve daha fazlası); her birinde çizgi önizlemesi ve kısa açıklama bulunur.

![Altı başlangıç fırçasıyla çizgiler](https://1000pro-1997.github.io/Chickxel/assets/changelog/brushes.gif)

### Sabitleyici, Kement Dolgusu ve Parmak
- **Sabitleyici** (0–10) Kalem, Fırça, Silgi ve diğer sürükleme araçlarının çizgilerini yumuşatır; durduğunuzda çizgi yetişir ve bıraktığınız yerde biter.
- **Kement Dolgusu** (Dolgu yuvasında) sürüklediğiniz şeklin içini doldurur.
- **Parmak** (Aydınlat/karart yuvasında) Photoshop'taki gibi çalışır: rengi alıp sürükler; güç ve boyut arttıkça daha uzağa taşır, kalem basıncı gücü düşürür. **Pikselleri it** yeni renk üretmeden pikselleri sıvılaştır gibi taşır.

![Dört renk şerit üzerinde parmakla yayma](https://1000pro-1997.github.io/Chickxel/assets/changelog/smudge.gif)

![Sol ve sağ tuşla Kement Dolgusu](https://1000pro-1997.github.io/Chickxel/assets/changelog/lasso-fill.gif)

## v1.14.169 (2026-12-19)

### Animasyon grafiğinde şekil noktaları ve tutamaçlar
- Grafik görünümünde anahtarların arasındaki eğri üzerinde küçük içi boş daireler (şekil noktaları) görünür. Birini sürükleyerek o aralığın şeklini doğrudan ayarlayın; Shift ile yalnızca bir yönde hareket eder.
- Bir anahtara veya şekil noktasına tıklayınca tutamaçları çıkar; ucunu sürükleyerek eğimi ve uzunluğu değiştirin (Unity eğri düzenleyicisi ve Blender'daki gibi). Shift uzunluğu korur, Alt yalnızca o tarafı hareket ettirir.
- Tutamaçlar serbest, hizalı, simetrik veya (şekil noktalarında) otomatik olabilir. Anahtarın **Tutamaçlar** alt menüsü onları yumuşatır, düzleştirir veya düz çizgi yapar.
- Eğriye sağ tıklayıp **Buraya şekil noktası ekle**yi seçin; şekil noktasına sağ tıklayarak onu silin ya da ayarlanan aralığı sıfırlayın. Unity dışa aktarımı şekli korur, Godot dışa aktarımı her kareye bir anahtar koyar.

### Daha fazla eğri şekli ve zaman çizelgesinde kaydırma
- Anahtar menüsündeki şekiller **Eğri** alt menüsüne taşındı ve altı yenisi eklendi: kübik hızlanma, yavaşlama ve hızlanıp yavaşlama, geri çekilip aşma, esnek başlangıç ve zıplayarak başlangıç.
- Anahtarların üzerinde fare tekerleği artık yatay kaydırır; Shift+tekerlek dikey kaydırır, Ctrl (Cmd)+tekerlek kareleri, Alt+tekerlek grafiğin değerlerini yakınlaştırır.
- Orta tuşla sürüklemek zaman çizelgesini kaydırır.

### Boş resimler yüklenmez
- **Galeriye Yükle**, resim boşsa (tüm pikseller saydam ya da tek renk, GIF'te tüm karelerde) bir mesajla durur; böylece el sürülmemiş yeni bir tuval yanlışlıkla paylaşılmaz.
- **Çevrimiçi Yayımla**, liste önizlemesi boşsa hata gösterir. Hareketli önizleme herhangi bir karede bir şey görünüyorsa geçer.

### Endonezce, Vietnamca ve Tayca metinler
- Endonezce, Vietnamca ve Tayca arayüz artık çevirilerini gösteriyor; önceden İngilizce görünüyordu.

## v1.14.168 (2026-12-07)

### Unity dışa aktarma, kaynak dosyaların zaten aktardıklarını kullanır
- Bir animasyonu Unity'ye aktarmak, kaynak .chickxel dosyalarının zaten aktardığı resimlerin ikinci bir kopyasını artık paketlemez: motorsuz bir PNG katman atlası da kullanılır (yerinde Unity'ye geçirilir, Unity'nin verdiği guid korunur), tek katmanlı ve tek kaplamalı bir belgenin düz PNG'si de.
- Animasyonda pivotu taşımak artık kopya oluşturmaz: nesne kaynak sprite'ı kullanmaya devam eder ve SpriteRenderer'ı farka göre kaydırılmış bir Sprite alt nesnesine konur.
- Eksik bir şey varsa bir pencere, her kaynak dosyaya ne yapılacağını (yeniden aktar, Unity'ye geçir, katman ve kaplama ekle ya da kullanılacak bir şey yoksa oluştur) ve animasyonun kendi atlasına hangi nesnelerin gireceğini gösterir; Kaynaklara aktar vurgulanır.

### macOS'ta Korece dosya adları
- Chickxel'in macOS'ta kaydettiği ve dışa aktardığı dosyalar artık birleşik Korece adlar kullanır; Unity ve diğer araçlar harfleri ayrık göstermez.
- Eski bir dosyayı yeniden kaydetmek adını ve .meta dosyasını da düzeltir.

### Animasyon adları ve dışa aktarma satırları
- Yeni bir animasyon, "Katman 1" yerine kaynak belgenin adını alır; hem kaydetme penceresinde hem dışa aktarma adlarında. Varsayılan adı koruyan satırlar kaydederken dosya adını izler.
- Çizim ve Animasyon dışa aktarma listelerindeki yeni satırlar "kaydederken de oluştur" açık olarak başlar.

## v1.14.167 (2026-12-07)

### Unity dışa aktarma kaynak dosyaların sprite'larını kullanır
- Bir animasyonu Unity'ye dışa aktarmak artık resimlerin kendi kopyasını paketlemez: prefab ve klipler, kaynak .chickxel dosyalarının dışa aktardığı katman sprite'larını gösterir. Bunlar yoksa veya güncel değilse, kaynak dosyalara bir Unity dışa aktarımı eklenip eklenmeyeceğini sorar (tüm kostümler dahil, kostüm varsa Sprite Library'lerle) ve onu oraya kaydeder. Bulunamayan resimler yine animasyonun kendi atlasına girer.

### Akıcı animasyon dışa aktarımları
- GIF, APNG, PNG, MP4 ve yeni sekme dışa aktarımları, sahnedeki Akıcı oynatma gibi anahtarlar arasını çizer (saniyede yaklaşık 50 kare). Sahne karesi başına bir resim almak için Anahtarlar arasını çiz seçeneğini kapatın. Dışa aktarma penceresinde artık resim ayarları (ölçek, yumuşak kenarlar, anahtarlar arasını çiz) var ve önizlemesi de aynı şekilde oynar.

### Önizlemelerde yakınlaştırma ve kaydırma
- Çizim önizlemesi veya Animasyon önizlemesi üzerinde kaydırarak fare çevresinde yakınlaştırın, herhangi bir fare düğmesiyle sürükleyerek kaydırın. Yakınlaştırma düğmesi bu durumda Elle gösterir; Sığdır'ı veya bir katı seçmek yeniden ortalar. Sürüklemeden tıklamak yine büyük pencereyi (sol) veya menüyü (sağ) açar.

### Her zaman oynayan animasyon önizlemesi
- Animasyon sekmesinde denetçinin üstündeki Önizleme paneli, oynatma çubuğundan bağımsız olarak her zaman oynar: sahne gibi çizer (aynı pikseller, efektler ve Akıcı ayarı) ve Çizim önizlemesiyle aynı düğmelere sahiptir: döngü ayarlı oynat/duraklat, FPS, yakınlaştırma ve arka plan. Hangi animasyonu göstereceğini seçin; üzerinde kaydırarak yakınlaştırın, sürükleyerek kaydırın (yakınlaştırma düğmesi Elle gösterir, Sığdır'ı veya bir katı seçmek yeniden ortalar). Fon açıkken önizleme fon resmini sahnedekiyle aynı yerde, çevresinde seçilen arka plan rengiyle gösterir. Paneli daraltın ya da dosya sekme çubuğunun sağ ucundaki (veya kendi başlık çubuğundaki) bölme düğmesiyle sahnenin yanında göstererek sahneyi ikiye bölün.

## v1.14.166 (2026-12-06)

### Dosya listesi küçük resimleri düzenlemeleri hemen izler
- Dosya listesi, açık belgenin güncel resmini yalnızca sekme değiştirince değil, her düzenlemeden kısa süre sonra gösterir; yapay zekanın MCP üzerinden yaptığı düzenlemeler de dahil.
- Diskte değişen bir dosya artık uygulama yeniden başlatılana kadar eski küçük resmini korumaz.

### Daha fazla 3D şekil: prizmalar, n kenarlı piramitler, düzgün çokyüzlüler, kapsüller, borular ve yuvarlama
- Pikselden 3D'ye içindeki 3D şekiller Prizma, Düzgün çokyüzlü, Kapsül ve Boru ekler. Prizmalar ve piramitler 3 ile 12 arasında kenar sayısı alır (üçgen, beşgen, altıgen vb.).
- Düzgün çokyüzlü, şekil kutusunu dolduran bir dörtyüzlü, sekizyüzlü, onikiyüzlü ya da yirmiyüzlü oluşturur.
- Yuvarlama, bir kutunun tüm kenarlarını veya bir prizmanın yan kenarlarını yuvarlar; öne bakan 4 kenarlı bir prizma yuvarlatılmış dikdörtgen olur.
- Boru, duvar kalınlığı Tüp ile ayarlanan içi boş bir silindirdir.

### API anahtarları, Ollama, OpenRouter, Grok ve DeepSeek ile yapay zeka sohbeti (beta)
- Claude, Codex ve Gemini oturum açma yerine bir API anahtarıyla da çalışabilir: anahtarı oturum açma ekranına yapıştırın; yalnızca bu bilgisayarda saklanır ve CLI'ya aktarılır.
- Sohbet listesindeki yeni yapay zekalar CLI olmadan doğrudan kendi API'leriyle konuşur: API anahtarıyla OpenRouter, Grok (xAI) ve DeepSeek; bu bilgisayarda çalışan modellerle Ollama.
- Diğer yapay zekalarla aynı düzenleyici araçlarını kullanırlar; araçları iyi kullanamayan modeller fazla ilerleyemeyebilir. DeepSeek resimleri göremez.
- Kayıtlı anahtarlar AI Durumu ve Ayarlar içinden kaldırılabilir.
- Dosya oluşturması veya düzenlemesi istendiğinde yapay zeka (sohbet ve harici bağlantılar) artık tek ve düzenli bir Chickxel projesi hedefler: diziler etiketli kareler, aynı boyuttaki varyantlar (karolar, silahlar, canavarlar) tek bir katmanın kaplamaları olarak.

### Yapay zeka animasyon yapabilir: 3D nesne katmanları ve Animasyon sekmesi
- Yapay zeka (sohbet ve Harici Yapay Zekâ Bağlantısı) 3D nesne katmanlarını kare başına döndürebilir, taşıyabilir ve ölçekleyebilir, iki anahtar arasına yumuşak dönüşler ekleyebilir, pivotlarını taşıyabilir ve 3D model dosyalarını yeni 3D katmanlar olarak ekleyebilir.
- Yapay zeka Animasyon sekmesinde çalışabilir: resim ekleyebilir, belge (3D katmanlar 3D nesne olur) veya boş grup nesneleri açabilir, bunları değiştirebilir, yumuşatmayla birlikte çok sayıda anahtar kareyi aynı anda ayarlayıp silebilir, sahne ayarlarını değiştirebilir, oluşturulan karelere bakabilir ve sonucu yeni bir sekmeye dönüştürebilir.
- Yapay zeka ayrı resim dosyalarını tek bir belgede tek bir katmanın kaplamaları olarak toplayabilir (dosya başına bir kaplama): tekil resimler tek kare olur, sprite sayfaları karelere bölünür (ızgara otomatik bulunur ya da belirli bir hücre boyutu veya sayısı verilir), hareketli dosyalar karelerini korur. Tuval büyür ve gerektiğinde kareler eklenir.
- Yapay zeka araç ayarlarındaki iki yeni araç grubu, 3D nesne katmanları ve Animasyon sekmesi, diğerleri gibi kapatılabilir. Animasyon sekmesindeki her yapay zeka değişikliği orada tek bir geri alma adımıdır.

### Endonezce, Vietnamca ve Tayca
- Uygulama artık Endonezce, Vietnamca ve Tayca gösterilebilir; böylece web sitesiyle aynı 14 dile sahiptir. Tercihler > Genel > Dil içinden birini seçin.
- Yapay zekanın yaptığı efektler de bu dillere çevrilir ve efekt dil listesi Portekizceyi uygulamanın kullandığı kod olan `pt-BR` olarak gösterir; böylece Portekizce çeviri tamamlanmış olarak işaretlenir.

### Birden çok animasyon nesnesini seçme, sürükleme ve silme
- Nesneler listesinde Ctrl+tıklama bir nesneyi ekler veya çıkarır, Shift+tıklama bir aralık seçer; bunları birlikte sürükleyin veya silin.
- Bir üst öğeyi silmek artık alt öğelerini bir düzey yukarı taşımak yerine onları da siler.
- Bir satırı seçtikten hemen sonra yeniden basmak yeniden adlandırma yerine sürüklemeyi başlatır; yeniden adlandırmak için çift tıklayıp bırakın.

### Yürüme ve saldırı gibi birden çok animasyon tek animasyon dosyasında
- Unity animasyon klipleri gibi, Animasyon sekmesinin oynatma çubuğunun başında animasyonları seçin ve ekleyin. Nesneler ve hiyerarşi ortaktır; animasyona göre yalnızca anahtarlar farklıdır.
- Menüsü animasyonları çoğaltır, yeniden adlandırır, sıralar ve siler, ayrıca her birinin oyun motorlarında döngüye girip girmeyeceğini ayarlar. Her şey tek bir `.chickxel-anim` dosyasına kaydedilir.
- Unity dışa aktarımı her animasyon için bir klibi Animator Controller durumları olarak yazar; Godot dışa aktarımı her birini AnimationPlayer içine koyar. Listedeki ilk animasyon varsayılan olarak oynatılır.
- Açık bir belgeyi sahneye sürüklemek artık bir dosyayı sürüklemekte olduğu gibi merkezini farenin altına koyar.

### Animasyon nesnelerini onay kutusuyla açıp kapatma, kare başına anahtarlı
- Nesneler listesindeki her satır artık Unity'de bir GameObject'i açıp kapatmak gibi bir onay kutusuyla başlar. İşareti kaldırmak nesneyi ve alt öğelerini gizler.
- Onay kutusunu değiştirmek geçerli kareye bir anahtar koyar; böylece nesneler animasyon sırasında görünüp kaybolabilir. Zaman çizelgesi bunu tam anahtarlarında değişen bir Görünür satırı olarak gösterir.
- Unity dışa aktarımı bunu GameObject active (m_IsActive) eğrisi olarak, Godot dışa aktarımı visible izi olarak yazar.

### Animasyonu dışa aktarma (GIF, APNG, PNG, MP4), dosya listesinde gruplama ve galeriye yükleme
- Animasyon sekmesinin altındaki Dışa aktar… her animasyonu GIF, APNG, kare başına PNG veya MP4 (ffmpeg gerekir) olarak yazar. Dosyalar `{dosya adı}@{animasyon}` olarak adlandırılır ve varsayılan olarak animasyon dosyasının yanına gider.
- `.chickxel-anim` dosyaları artık dosya listesinde ilk kare küçük resmiyle görünür ve dışa aktarılan dosyalar altlarında gruplanır. Birine tıklamak onu Animasyon sekmesinde açar (Dosya > Aç da çalışır).
- Animasyon sekmesi görünürken Galeriye Yükle seçili animasyonu oluşturur ve GIF veya PNG olarak yükler.

### Animasyon nesneleri için kaplama seçme
- Kaplamaları olan katmanlar artık Nesneler listesinde satırlarının sağında geçerli kaplama adını gösterir; başka bir kaplamaya geçmek için tıklayın.
- Tüm kaplamalar aynı boyut ve pivotla gelir; böylece geçiş nesneyi yerinde tutar ve animasyon dosyasına kaydedilirler.

### Animasyon sekmesinin dosya listesinde çift tıklama dosyayı Çizim'de açar
- Animasyon sekmesinin dosya listesinde bir resme çift tıklamak artık Çizim ekranına geçip onu açar. Nesne olarak eklemek için sahneye sürükleyin veya Resim ekle'yi kullanın.
- Animasyon dosyaları (.chickxel-anim) çift tıklamayla hâlâ Animasyon sekmesinde açılır.

### Animasyon sekmesinin dosya bölmesini katlama
- Animasyon sekmesinin araç çubuğunun üstündeki klasör düğmesi, Çizim ekranının dosya bölmesi gibi soldaki Dosyalar ve Açık belgeler bölmesini katlar ve açar. Bir sonraki sefere de katlı kalır.

### Animasyon nesnelerini kopyalama, kesme ve yapıştırma
- Nesneler listesinde Ctrl+C, Ctrl+X ve Ctrl+V seçili nesneleri alt öğeleriyle birlikte kopyalar ve yapıştırır (sağ tıklama menüsünde de). Başka bir animasyon dosyasına da yapıştırılabilirler.
- Çoğalt (Ctrl+D) artık alt öğeleri de kopyalar ve seçili birden çok nesnede aynı anda çalışır.
- Seçili anahtar kareler kopyalanabilir (Ctrl+C), kesilebilir (Ctrl+X) ve geçerli kareye yapıştırılabilir (Ctrl+V); aralıklar, değerler ve geçişler aynı kalır, tek bir nesnenin anahtarları seçili nesneye yapıştırılır. Anahtarların sağ tık menüsünde de var.

### Animasyon nesneleri için Çizimde düzenle
- Bir nesneye sağ tıklayıp Çizimde düzenle'yi seçerek Çizim ekranına geçin, geldiği dosyayı veya açık belgeyi açın ve aynı adlı katmanı seçin.
- Kaynağı bulunamazsa resmi yeni bir belge sekmesinde açılır.

### Animasyon resmi oynatma ilk etiketle başlar ve anahtarlar silindikten sonra korunur
- Animasyon sekmesine eklenen etiketli bir belge artık başta yalnızca ilk etiketini oynatır. Etiket yoksa eskisi gibi tüm kareleri oynatır.
- Denetçinin Animasyon grubunda tüm oynatma anahtarlarını silmek artık, konum anahtarlarını silmenin konumu koruması gibi, oynatılanı (etiket, kare, aralık, döngü ve hız) korur.

### Animasyonlar için tek dışa aktarma penceresi (Ctrl+E)
- Animasyon sekmesinde Ctrl+E veya alttaki Dışa aktar… tek bir pencerede GIF, APNG, kare başına PNG, MP4, Unity veya Godot seçer. Ayrı Unity ve Godot düğmeleri bu pencereye taşındı.

### Animasyon içe aktarma bölmesinde Animasyonlar düğmesi
- Animasyon sekmesinin solundaki içe aktarma bölmesinde yalnızca animasyon dosyalarını (.chickxel-anim) gösteren yeni bir Animasyonlar düğmesi var. Açmak için birine çift tıklayın.

### Üst katman efektleri Animasyon'da Çizim'dekiyle aynı görünür
- Alt katmanlarla birlikte olarak ayarlanmış bir üst katmandaki efekt (örneğin bir karakterin çevresindeki dış çizgi), Animasyon'a getirildiğinde her parça onunla çizilmiş gibi parçalar arasında bölünür: efektin değiştirdiği bir piksel orada çizilen parçaya, resmin çevresindeki yeni bir piksel (dış çizgi, gölge) en yakın parçaya gider. Karakter Çizim'dekiyle aynı görünür ve bir parçayı döndürmek dış çizginin kendi payını da onunla götürür.
- Kalıcı olarak uygula artık Alt katmanlarla birlikte efektlerde de çalışır. Değişen pikseller alt katmanlar arasında aynı şekilde bölünür (parçalar sığacak şekilde büyür).
- Katman opaklığı resme işlenmek yerine nesnenin opaklığı olarak gelir; böylece bir üst öğe alt öğelerini de soldurur.

### Animasyon efektleri: kesme izi
- Animasyon araç çubuğunda dosyalar düğmesinin altındaki yeni efektler düğmesi, Çizim'in efekt listesi gibi sol sütunda Animasyon efektleri listesini açar: tek başına sütunu doldurur, dosyalarla birlikte sütunu üst ve alt olarak paylaşırlar. Her efekt hareketli bir önizleme gösterir ve bir arama kutusu vardır. Bir efekti zaman çizelgesinde bir nesne satırına (o karede başlar) veya sahnedeki bir nesneye sürükleyin; çift tıklama onu seçili nesneye ekler.
- Kesme izi, bir silahın savrulduğu yere hilal çizer. Varsayılan olarak ekran çözünürlüğünde yumuşak çizilir: parlak bir dış kenar ve solup giden yarı saydam bir iç kısım. Resim pikselleriyle boya ile aynı görünüm resim pikseli ızgarasında piksel sanatına dönüştürülür: her pikselin parlaklığı üç tondan biri olur (kenar, ışık, bant rengi) ve yarı saydam iç kısım üç opaklık basamağını (%35, %65, %100) korur, tek başına kalan pikseller kaldırılır. Bant rengi, Çizim'in efekt renkleri gibi düz renk veya degrade olabilir: degrade izin başından kuyruğuna doğru ilerler ya da zamanla değişen tek renk olarak efekt oynarken değişir: en yeni kenar parlaktır, eski kısımlar incelir, efekt bittikten birkaç kare sonra titreşimle (dither) solar. Nesnenin pivotundan en uzak pikseli uç olarak alır, bu yüzden pivotu sapa koyun.
- Yapay zeka Animasyon sekmesinin animasyonlarını yönetebilir (yeni, seçme, yeniden adlandırma, döngü, silme) ve farklı bir hareketi geçerli animasyonun ardına anahtar eklemek yerine kendi adlı animasyonuna koyar.
- Yapay zeka sohbet penceresi: pencere dar olduğunda Görüntü, Tuvali ekle, Eskiz defteri ve Yalnızca geçerli dosya düğmeleri küçülür (simgeler kalır, adlar kısaltılır; üzerine gelmek tam adı ve açıklamayı gösterir) ve Gönder her zaman tamamen görünür kalır.
- Animasyon sekmesi artık beta olarak işaretli değil; bunun yerine Animasyon efektleri beta olarak işaretlendi.
- Efektler zaman çizelgesinde çubuk olarak görünür: taşımak için sürükleyin, uzatmak için uçlarını sürükleyin, kaldırmak için sağ tıklayın veya Delete'e basın. Efektin ayarları (kareler, renkler, iz uzunluğu, bant başlangıcı, titreşim, önde) denetçinin üstünde görünür. Her animasyon kendi efektlerini tutar ve bunlar GIF, video ve resim dışa aktarımlarına çizilir.

### Animasyon zaman çizelgesi: Tümü satırı ve anahtar işaretleri
- Zaman çizelgesinin en üst satırı Tümü, her nesnenin anahtarlarını kare başına toplar. O karedeki tüm anahtarları seçmek (ve sürüklemek) için oradaki bir anahtara, tüm anahtarları seçmek için ada tıklayın.
- Herhangi bir anahtarı olan kareler, kare numaralarının altında küçük bir işaret alır.

### Animasyon kaldığınız yerden yeniden açılır
- Animasyon dosyaları, Çizim'deki belgeler gibi sahnenin üstündeki sekmelerde açılır. Yeni ve Aç bir sekme ekler ve her sekme kendi geri alma geçmişini, seçimini ve karesini tutar.
- Animasyon sekmesinde açık olan animasyon dosyaları, Chickxel bir sonraki başlatıldığında aynı sekme seçili olarak yeniden açılır.
- Fon ve yakalama düğmeleri üst çubuğa, AI düğmesinin yanına taşındı (Animasyon kendi penceresindeyken sahnenin üstünde kalırlar).
- Bir animasyon dosyasını açmak, bağlı belgelerindeki değişiklikleri (yeni efektler vb.) yalnızca Çizim'e uğradıktan sonra değil hemen getirir.

### Alt katmanları olan bir katmana eklenen efektler alt katmanları da kapsar
- Alt katmanları olan bir katmana (örneğin bir karakter) eklenen efekt artık baştan alt katmanlarıyla birleştirilmiş resme uygulanır; böylece üst katmandaki dış çizgi tüm karakterin çevresinden geçer.
- Araç ayarlarındaki efekt ayarlarında artık Uygulama hedefi (Yalnızca bu katman · Alt katmanlarla birlikte) var; böylece Efektler penceresini açmadan değiştirebilirsiniz.

### Zaman çizelgesinde seçilen efektin ayarları araç ayarlarının üstünde görünür
- Zaman çizelgesinde bir efekt seçmek artık ayarlarını Araç ayarları panelinin en üstünde gösterir; böylece bulmak için aşağı kaydırmanız gerekmez.

### Animasyon nesneleri geldikleri belgeye bağlı kalır
- Çizim'de bir katmanın resmini veya pivotunu değiştirmek artık o belgeden alınan animasyon nesnelerinde hemen görünür (yeniden sürüklemeye gerek yok). Taşınan bir pivot resmi yerinde tutar.
- Animasyon'da bir pivotu değiştirmek o katmanın pivotunu da değiştirir (açık olmayan bir belge bir Çizim sekmesinde açılır; kaydetmeyi siz yaparsınız).

### Animasyon dışa aktarımı Çizim'deki gibi bir dışa aktarma listesi kullanır
- Animasyon Dışa aktarma penceresi (Ctrl+E) artık Çizim'inkine benzer: solda dışa aktarma listesi, ortada biçim, ad, konum ve animasyonlar, sağda oynayan bir önizleme.
- Liste animasyon dosyasına kaydedilir ve kutusu işaretli satırlar her kaydettiğinizde (Ctrl+S) yeniden oluşturulur.

### Animasyon zaman çizelgesini kendi penceresine ayırma
- Animasyon oynatma çubuğunun sağ ucundaki Ayır düğmesi, oynatma çubuğunu ve zaman çizelgesini büyütebilmeniz için kendi penceresine taşır (sahne tüm orta paneli kaplar). Geri koymak için pencereyi kapatın.

### Animasyon sekmesinde de kaplama önizlemeleri
- Bir animasyon nesnesinin kaplama çipi artık zaman çizelgesinin kaplama çipiyle aynı menüyü açar. Önizleme olarak göster açıkken her kaplama seçilecek bir resim kartıdır (ikisi ayarı paylaşır).

### Açılır liste açıkken düğmeler ilk tıklamaya yanıt verir
- Bir açılır liste veya ad önerisi listesi açıkken başka bir düğmeye tıklamak listeyi kapatıyor ama başka bir şey yapmıyordu, bu yüzden ikinci bir tıklama gerekiyordu. Tıklama artık listeyi kapatır ve düğmeye basar.
- Aynı düzeltme Animasyon sekmesinin zamanlama balonu, yapay zeka sohbetinin resim balonu ve karo seti panelindeki karo ve otomatik karo menüleri için de geçerlidir.

### Yapay zeka sohbetinden veya Piksele Dönüştür'den resim eklemek Çizim sekmesine geçer
- Yapay zeka sohbetindeki Yeni katman olarak ekle ve Piksele Dönüştür'deki Uygula, başka bir sekme görünürken artık Çizim sekmesine geçer; böylece eklenen resmin dönüştürme modu hemen ekranda olur.
- Hiçbir şey açık değilken resim aynı şekilde Çizim sekmesinde yeni bir belge olarak açılır.

### Zaman çizelgesinde üzerine gelince tam etiket adları
- Bir etiket adı zaman çizelgesinin etiket şeridindeki kutusuna sığmadığında, etiketin üzerine gelmek tam adı bir araç ipucunda gösterir.
- Sığan adlar araç ipucu göstermez ve etikete basmak fare yeniden hareket edene kadar onu gizler.

### Oynatma seçili kareleri döngüye alır
- Zaman çizelgesinde iki veya daha fazla kare başlığı seçiliyken (sürükleme, Shift+tıklama veya Ctrl+tıklama) oynatma yalnızca o kareleri döngüye alır; yan yana olmayan kareler sırayla oynatılır.
- Seçili bir etiket yönü ve bir kez oynatma ayarıyla hâlâ önceliklidir. Hücreleri veya katmanları ya da tek bir kareyi seçmek yeniden tüm kareleri oynatır.
- Oynatırken seçimi değiştirmek döngüyü hemen günceller.

### Önizleme oynatma ayarları: bir kez oynat, belirli sayı, sonda duraklama
- Önizlemenin oynat düğmesinin yanındaki ok oynatma ayarlarını açar. Varsayılan hâlâ sonsuz döngüdür.
- Bir kez oynat her basışta ilk kareden bir tur oynatıp durur; Belirli sayı o kadar tur oynatır.
- Son kareden sonra altındaki Duraklat (ms), başa dönmeden önce son kareyi o kadar daha uzun gösterir. Ayarlar uygulamayla birlikte kaydedilir.

## v1.14.165 (2026-12-05)

### Betik efektleri 3D nesne katmanlarını döndürüp ölçekleyebilir
- Bir betik efekti `transform(t, ctx, s)` bildirerek bir 3D nesne katmanının dönüşünü, ölçeğini ve konumunu her karede değiştirebilir; model diğer efektlerden önce bu pozla yeniden çizilir, böylece dönen ya da nabız gibi atan bir 3D nesne anahtar gerektirmez.
- Diğer katmanlarda aynı efekt resmi düz bir kart gibi ele alır: ölçek X/Y ve dönüş pivot etrafında uygulanır (Y etrafında döndürmek resmi daraltıp aynalar), konum ve ölçek Z yok sayılır.
- `transform` içeren bir efektin `render`'a ihtiyacı yoktur ve yayımlanırken her zaman `3d` etiketini alır. Yapay zeka efekt rehberi ve kod tamamlama yeni işlevi tanır.
- `transform` içeren bir efektin önizlemeleri (Efekt Oluşturucu, efekt kutusu, paketler) 3D bir civciv döndürür: önizleme civcivinin kahverengi dış çizgisi olmadan, yuvarlatılmış ve genişliği kadar derin hali; döndükçe yanları görünür.

### Dönüştürme modunda ölçek tutamaçları
- Hücre dönüştürme ve Tüm katmanı dönüştür artık dönüş merkezi işareti yerine animasyon sahnesindeki ölçek aracıyla aynı tutamaçları gösteriyor: kırmızı X çubuğu ile yeşil Y çubuğunun uçlarındaki kareler ve ortadaki beyaz kare.
- Yalnızca o ekseni ölçeklemek için X veya Y karesini sürükleyin (Shift ile ikisi birden), eşit ölçeklemek için ortadaki kareyi sürükleyin.
- Dönüş merkezini Alt ile ortadaki kareyi sürükleyerek taşıyın; sıfırlamak için ortadaki kareye çift tıklayın.

### 3D katmanın tuval boyutunu değiştirmek nesnenin boyutunu korur
- Bir 3D nesne katmanı seçiliyken alanını Tuval boyutu (Ctrl+Alt+C) ile değiştirmek artık diğer katmanlardaki gibi çalışır.
- Yalnızca kenar boşluğunu büyütüp küçültmek nesnenin piksel boyutunu ve konumunu korur; resmi de germek ya da daraltmak nesneyi aynı oranda büyütür ya da küçültür.
- Önceden alan büyütülünce model de onunla birlikte büyürdü.

### Yapay zeka efektleri her zaman tüm uygulama dilleriyle gelir
- Yapay zeka bir efekt yazdığında veya düzenlediğinde artık adı, açıklamayı ve ayar adlarını yalnızca İngilizce değil, her zaman tüm uygulama dillerinde ekler.
- Yerleşik efektler, şekil kalemi setleri ve gradyanlar ile çevrimiçi mağazadaki resmi paketler artık adlarını, açıklamalarını ve ayar adlarını tüm uygulama dillerinde gösterir.
- Yapay zeka bir efekt yazdığında veya denetlediğinde hangi dillerin eksik olduğu bildirilir ve tüm uygulama dilleri doldurulana kadar denetim başarısız olur.

### Yol izleme efektleri 3D ve parça katmanlarında çalışır
- Bir parça ya da 3D nesne katmanında başka bir katmanı okuyan efekt (örneğin yol izleme) artık yalnızca katmanın kendi alanı ve kenar boşluğunu değil, normal bir katmandaki gibi tüm tuvali görür ve üzerine çizer.

### Animasyon denetçisi yerel veya genel değerleri gösterir
- Animasyon denetçisindeki Konum, Dönüş ve Ölçek ve opaklık gruplarının her birinin üstünde Yerel/Genel düğmesi var. Genel, üst öğenin konumu, dönüşü, ölçeği ve opaklığı dahil sahne uzayındaki değerleri gösterir ve düzenler; Yerel, eskisi gibi üst öğeye göre değerleri gösterir.
- Anahtarlar hâlâ üst öğeye göre değerleri saklar. Üst öğe döndürülmüşse bir genel ekseni düzenlemek diğer yerel eksenleri de değiştirebilir.
- Her konum ve dönüş değerinin yanındaki eklenecek miktar kutusu ve ekle düğmesi kaldırıldı.

### Yeni animasyonlar perspektifsiz başlar
- Yeni bir animasyon sahnesi kameranın Perspektif ayarı kapalı başlar, böylece Z yalnızca çizim sırasını belirler. Sahne grubundan açabilirsiniz.
- Kaydedilmiş animasyonlar kaydedildikleri ayarı korur.

### Unity ve Godot dışa aktarma düğmeleri alt çubukta
- Unity'ye… ve Godot'ya… artık kendi denetçi grupları yerine Animasyon alt çubuğunun sağ ucunda duruyor.
- Dışa aktarmanın neleri içerdiğini görmek için fareyi düğmelerden birinin üzerine getirin.

### Görüntüye işle pikselleri 1:1 korur
- Yeni animasyonlar 1 ölçeğinde işlenir, böylece 1 ölçeğindeki bir resim özgün piksel boyutunda çıkar. Eski varsayılan 4 ölçeğiydi.
- Döndürülmemiş resimler işlenirken tam piksellere oturur, böylece pikseller arasına yerleştirilmiş bir resim artık bulanıklaşmaz ve sonucu bir piksel büyütmez.
- Kenarları yumuşat artık yeni animasyonlarda kapalı, böylece işlenen resimler yarı saydam kenarlar olmadan keskin pikselleri korur.

## v1.14.164 (2026-12-04)

### macOS dosya pencereleri uygulama dilini izler
- macOS'taki aç ve kaydet pencereleri (düğmeler, kenar çubuğu) artık her zaman Korece yerine Ayarlar'da seçilen dilde görünür.
- Ayarlar'da dili değiştirmek, uygulama yeniden başladıktan sonra bu pencereleri de değiştirir. İçlerindeki tarihler ve sayılar hâlâ sistem bölgesini izler.

### 3D katmanlar Animasyon'da 3D olarak döner
- Animasyon'da bir 3D katmandan getirilen nesne, X, Y veya Z ekseninde döndürdüğünüzde düz bir resmi eğmek yerine modelini döndürür. Sıfır dönüşte önceki gibi belgedeki resmi gösterir.
- Kaydedilen animasyonlar modeli korur; Unity ve Godot dışa aktarımları dönen modeli her kare için bir resme işler.
- 3D katman satırları zaman çizelgesinde ve Animasyon hiyerarşisinde mor renklidir, küp simgesi de mordur.
- Dönüş Y, modeli dünyanın yukarı ekseni etrafında yerinde çevirir; böylece yukarıdan görülen bir model eğilmek yerine döner tabla gibi döner. X ekranın yatay ekseni etrafında, Z ise ekran düzleminde döndürür.

### 3D eğitimleri güncel ekranlarla uyumlu
- "3D'yi piksel sanatına dönüştür" ve "Piksellerden 3D yap" eğitimleri dönüştürme düğmesini ekranda göründüğü gibi adlandırır (örneğin "2D piksele dönüştür (beta)").
- "Piksellerden 3D yap" içinde "Ayrıntılı 3D ayarları…" adımı artık modeli açıyı, ışığı ve kareleri seçmek için 3D model sekmesine gönderdiğini açıklıyor; yeni bir adım da "3D orijinal" ve ışık modunu gösteriyor.
- 3D model görünüş adımı ayrıca ışık modunu, Dither'ı, Ton kaydırma'yı ve Dış kenarları aydınlat'ı tanıtıyor.

### 3D metin düzeltmeleri
- Piksellerden 3D yap içindeki "Ayrıntılı 3D ayarları…" düğmesi çevirilerde artık kesilmiyor.
- Ton kaydırma ipucu artık gölgelerin, gerçekte olduğu gibi, mora kaydığını söylüyor.
- Dither, Kararlı, Ton kaydırma, Dış kenarları aydınlat, Tek karelik çizgileri at ve yerleşik efekti geri alma sorusu her dile çevrildi.

### 3D katman ve animasyon 3D düzeltmeleri
- Animasyon'da döndürülen bir 3D nesne o kare için katmanının efektlerini korur. Önceden döndürmek efektleri kaldırıyordu.
- Unity ve Godot dışa aktarımlarında dönen bir 3D nesnenin alt öğeleri motorda da onunla birlikte döner.
- Bir 3D hücresinin silindiği tüm kareleri kopyalayıp yapıştırmak nesneyi orada gizli tutar ve o karenin konumunu, dönüşünü ve ölçeğini de getirir.
- Belgeleri birleştirmek, "Ortak belge ışığı" kullanan 3D katmanların tek bir ışığı paylaşmasını sağlar.
- "Işık yok" artık parlak yarı saydam malzemelere gökyüzü yansıması eklemiyor.

### 3D nesne tutamaçları 3D önizleme ve animasyon sahnesi gibi
- 3D Döndür, 3D model önizlemesiyle aynı tutamaçları kullanır: X ve Y halkaları modelle birlikte döner; Y halkasını yana, X halkasını yukarı veya aşağı, dıştaki Z halkasını çevresinde sürükleyin ya da serbestçe döndürmek için halkaların dışında sürükleyin. O taraftan bakmak için sol alttaki bir eksen ucuna tıklayın; katmanın ışığını taşımak için güneşi veya Ön–Arka çubuğunu sürükleyin.
- 3D Taşı, animasyon sahnesindeki gibi eksen okları gösterir: yalnızca o eksen boyunca taşımak için X (kırmızı), Y (yeşil) veya Z (mavi) oku, ekran düzleminde taşımak için ortadaki kareyi sürükleyin.
- 3D Taşı, 3D Pivot veya tuvaldeki Taşı aracının ortadaki karesini sürüklerken Shift'i basılı tutmak, taşımayı sürüklemeye en yakın eksende tutar.
- Tutamaçlar işaretçinin altında sarıya döner ve her yakınlaştırmada aynı boyutta kalır.

### Tuval dışındaki pikseller her katman için aynı görünür
- Bir parça veya 3D katman seçiliyken, görünür her katmanın (alt öğeler dahil) tuval dışına taşan kısımları artık normal bir katman veya grup seçiliyken olduğu gibi tuval dışı görünüm ayarıyla gösterilir. Önceden diğer katmanlar tuval kenarında kesiliyordu.
- Seçili parçanın tuval dışındaki kendi pikselleri de tam güçte gösterilmek yerine aynı ayarı izler.

### 3D katman karelerini kopyalama ve temizleme
- Bir 3D katmanın karesini kopyalayıp başka bir kareye yapıştırmak hata göstermek yerine konumunu, dönüşünü ve ölçeğini kopyalar. Farklı bir 3D katmana yapıştırmak onu o katmanın modeliyle yeniden çizer.
- Bir 3D katmanın hücresini silmek nesneyi yalnızca o karede gizler. O karede nesneyi döndürmek veya oraya bir 3D hücresi yapıştırmak onu yeniden gösterir; modeli veya diğer kareleri değiştirmek gizli tutar.

### 3D katmanlar otomatik kayıttan sonra 3D kalır
- Otomatik kayıt artık 3D katmanların modellerini kaybetmiyor. Önceden otomatik kaydedilmiş bir dosyayı yeniden açmak 3D katmanları düz piksel katmanları olarak gösteriyor ve her karenin konumunu, dönüşünü ve ölçeğini kaybediyordu.

### Pikselden 3D'ye içinde palet açık
- Pikselden 3D'ye, son seferde katlanmış olsa bile her zaman palet sütunu gösterilerek açılır. Sol sütun katlandığını hâlâ hatırlar.

### 3D katman piksel katmanına dönüşünce araçlar hemen değişir
- Bir 3D katmanı piksel katmanına dönüştürmek (veya bunu geri almak) artık başka bir katman seçene kadar 3D araç ayarlarını tutmak yerine araç çubuğunu ve araç ayarlarını hemen o katmanın araçlarına geçirir.

### 3D katmanlar için ortak ışık ve ışıksız mod
- Işık modu (Bu katmanın ışığı, Ortak belge ışığı veya Işık yok (orijinal renkler)) 3D nesne araç ayarlarında, 3D model'in Aydınlatma grubunda ve Pikselden 3D'ye içinde bulunur. Orada seçtiğiniz mod, katmanı eklediğinizde veya uyguladığınızda katmana geçer.
- Ortak ışıktaki katmanlar tek bir ışık yönü ve parlaklığı kullanır; bunu bir katmanda değiştirmek hepsini tek bir geri alma adımında yeniden çizer.
- Işık yok, orijinal malzeme ve doku renklerini gölgelendirme olmadan çizer ve 3D Döndür'ün güneş tutamaçları gizlenir.

### 3D düzenlemesinin hangi kareleri değiştireceğini seçin
- 3D nesne araç ayarları Uygulama hedefi ile başlar: Yalnızca bu kare, Tüm kareler, Bu kareden sona veya Baştan bu kareye.
- Bir konum, dönüş veya ölçek sayısı yazmak yalnızca o değeri bu karelere koyar; Sıfırla ve Önceki kareden de bunlara uygulanır.
- 3D Taşı, Döndür ve Ölçekle araçlarıyla sürüklemek bu karelerin her birine aynı miktarı ekler; böylece kareler arasındaki hareket korunur.

### Pikselden 3D'ye şekilleri için şekil önizlemesi
- 3D şekil ayarlarında Yön'ün yanındaki küçük bir resim, seçilen şekli açılı olarak ve yönü için sarı bir okla gösterir (uzağa bakıyorsa kesikli). Şekli, yönü, üst boyutu ve tüp kalınlığını izler.

### Eksen başına 3D nesne ölçeği ve taşınabilir pivot
- 3D Ölçekle'de modelin kendi eksenleri boyunca geren X, Y ve Z tutamaçları var; ortadaki kare hâlâ eşit ölçekler. Araç ayarları Ölçek X, Y ve Z'yi gösterir.
- Yeni 3D Pivot aracı ve Pivot X, Y, Z sayıları nesnenin etrafında döndüğü ve ölçeklendiği noktayı taşır; nesne yerinde kalır.
- Konum, Dönüş, Ölçek ve Pivot satırları artık araç ayarları paneline sığıyor.

### Her yerde tek bir dönüştürme tutamacı seti
- Tuvaldeki Taşı aracı, 3D Taşı ve animasyon sahnesiyle aynı X ve Y oklarını ve ortadaki kareyi gösterir; yalnızca o eksen boyunca taşımak için bir oku sürükleyin ya da en çok taşıdığınız eksende kalmak için Shift'i basılı tutun.
- Animasyon sahnesi de aynı tutamaçları kullanır ve Pivot aracında artık eksen okları var.
- 3D döndürme, 3D önizlemede (3D model içe aktar, Pikselden 3D'ye) ve 3D katmanlarda aynı şekilde çalışır: aynı renkli X, Y, Z halkaları, halkaların dışında sürüklemek döner tabla gibi döndürür ve Shift 15°'lik adımlarla döndürür.
- Bir 3D nesneyi taşımak (ortografik görünüm) artık onu tam piksellerle kaydırır; böylece piksel şekli kesirli konumlarla değişmek yerine nereye koyarsanız koyun aynı kalır.
- Katmanının ötesine taşınan bir 3D nesne artık kesilmiyor: katman sığacak şekilde büyür ve tuval dışındaki kısım, diğer katmanların tuval dışındaki resimleri gibi gösterilir.

### Türkçe arayüz dili ve kılavuz
- Türkçe artık uygulamayla birlikte geliyor. Tercihler > Genel > Görüntüleme dili bölümünden Türkçe'yi seçip yeniden başlatın; Türkçeye ayarlı bir bilgisayar Türkçe başlar.
- Uygulama içi kılavuz (F1) ve web sitesi (ana sayfa, indirme ve kılavuz sayfaları) da Türkçe.

### Pikselden 3D'ye düzeltmesi
- Pikselden 3D'ye modelleri, düz çizgilerde de keskin kare kenar ve köşelere sahip: yalnızca gerçek eğimler ve yuvarlak şekiller açılı veya yumuşaktır, düz yüzlerin kenarları artık pahlanmıyor.
- Pikselden 3D'ye modelleri çok daha az köşe noktası kullanır: tek renkli düz alanlar tek büyük bir yüz olur (kaydedilen 3D dosyalarında da).
- Dolu bir şeklin kenarı boyunca uzanan sığ düz bir çizgi artık eğimin yanındaki yüzde küçük delikler bırakmıyor.
- Yüz listesi önce altı ana yüzü (Ön, Arka, Sol, Sağ, Üst, Alt) gösterir; gizli katmanlar ve iç yüzler aşağıda gelir.
- 3D model sekmesindeki ayarlar geri alınabilir ve yinelenebilir (Ctrl+Z, Ctrl+Shift+Z veya Ctrl+Y ve sekme gösterilirken Düzen > Geri al).
- Düzen > Geri al ve Yinele yalnızca baktığınız sekmede çalışır: Pikselden 3D'ye, 3D model ve Animasyon'da o sekmeyi geri alır, gizli çizimi asla geri almaz.
- 3D model sekmesinde Pikselden 3D'ye ile aynı düğmeler var: 3D dosyası olarak kaydet…, 3D katman olarak ekle ve Piksel olarak ekle. İçe aktar artık 2D piksele dönüştür (beta).
- Efekt Oluşturucu AI artık mümkün olduğunda bir efektin adını, açıklamasını ve ayar adlarını her uygulama diline çevirir.
- Yeniden adlandırılan düğmeler: Piksel olarak dışa aktar artık Piksel olarak ekle, Katman olarak ekle artık 3D katman olarak ekle (3D model penceresinde de) ve 3D'de çiz artık Ayrıntılı 3D ayarları oldu.
- Yalnızca renk'te Ayrıca boya ile bir ok var: Yalnızca bu yüz, Komşu yüzler de (boya kenarların etrafından dolanır), Karşı yüz de veya Buradan geçen tüm yüzler.
- Yüzü göster'in yanında yeni 3D orijinal anahtarı: 3D önizleme, piksele dönüştürülmeden önceki yumuşak 3D şekli gösterir.

## v1.14.163 (2026-12-04)

### 3D'yi piksele dönüştürürken daha fazla düzenleme seçeneği
- 3D model içe aktar penceresinde başlangıçta hepsi kapalı yeni seçenekler var: Gölgelendirme adımları yanında Dither ve Kararlı, ayrıca Ton kaydırma, Dış kenarları aydınlat ve Tek karelik çizgileri at.
- Dither komşu gölge bantlarını 4×4 dama deseniyle karıştırır; Ton kaydırma, piksel sanatındaki renk rampaları gibi gölgeleri mora, ışık alan yerleri sarıya kaydırır.
- Dış kenarları aydınlat, kutu köşeleri gibi dışa dönük kenarları aydınlatır.
- Animasyonlarda Kararlı, gölge sınırlarının kareler arasında titremesini önler; Tek karelik çizgileri at ise yalnızca tek bir karede görünen iç çizgi piksellerini kaldırır.

### Kendi kareleri olan resimler için animasyon anahtarları
- Birden çok karesi olan bir resmin denetçisinde Animasyon grubu var: geçerli kareden itibaren neyin oynayacağını (Tüm kareler, Chickxel belgesinden bir etiket, Tek kare veya Aralık), sonunda ne olacağını (Döngü, Bir kez, Ping-pong) ve hızı seçin.
- Değiştirmek geçerli kareye turuncu bir animasyon anahtarı ekler. Animasyon bu anahtarda yeniden başlar ve bir sonrakine kadar sürer.
- Zaman çizelgesinde bir nesneyi açınca, oynayanın adını gösteren turuncu çubuklarla bir Animasyon satırı görünür; animasyon anahtarı olan kareler nesne satırında turuncu hücre alır, böylece diğer anahtarların yanında da görünür kalır.
- Oyun motoruna dışa aktarma ve resim dışa aktarma bu anahtarlara uyar.

### 3D nesne katmanları
- Yeni 3D nesne katmanı (Kare·Katman menüsü veya zaman çizelgesinin Yeni menüsü): 3D model penceresinde bir 3D model dosyası seçin ya da Pikselden 3D'ye içinde Katman olarak ekle'ye basın. Model ve yan dosyaları projenin içinde saklanır.
- Katmanı seçince araç çubuğu 3D Taşı, 3D Döndür ve 3D Ölçekle araçlarına geçer. Tuvalin herhangi bir yerinde sürüklemek yalnızca geçerli kareyi değiştirir; araç ayarları konumu, dönüşü ve ölçeği sayı olarak gösterir.
- Her kare kendi dönüşümünü tutar ve aradaki kareler doldurulmaz; sonuç katman sırasına göre birleştirilip düz 2D piksel olarak dışa aktarılır.
- Katmana sağ tıklayıp 3D modeli yeniden aç… (görünüşü, boyutu veya modelin kendisini değiştirir, tüm kareleri yeniden çizer) ya da üzerine boyamak için Piksel katmanına dönüştür'ü seçin.

### Pikselden 3D'ye: karşıt yüzler kendi paylarını korur
- Karşıt iki yüz de çizildiğinde ve payları bloğu bölüştüğünde (varsayılan olarak yarı yarıya), bir yüzü düzenlemek artık diğerini değiştirmez; böylece alt yüzü boyadığınızda üstten kazılan çukur yerinde kalır.
- Pay penceresi sayıyı değiştirirken açık kalır, bir kapatma düğmesi vardır ve aynı etikete yeniden tıkladığınızda kapanır.
- Pencere açıkken 3D önizleme her yüzü adıyla ve hücre sayısıyla etiketler.

### Efektler penceresi: sürüklerken önizleme, Shift ile kırpma
- Bir efekt satırını ya da efekt veya hazır ayar sekmelerinden bir kutuyu listeye sürüklerken tuval, önce/sonra önizlemesi ve kare şeridi sonucu hemen gösterir. Esc'ye basmak veya listenin dışına bırakmak iptal eder.
- Sürüklerken Shift'i basılı tutarsanız efekt, işaretçinin altındaki satırın alt öğesi olarak bırakılır: o efektin hemen arkasına, Üstteki efekte kırp açık olarak yerleşir.

### Diğer düzeltmeler ve iyileştirmeler
- Animasyon sekmesi, henüz test aşamasında olduğu için (beta) olarak işaretlendi.

## v1.14.162 (2026-12-03)

### Sekiz yeni arayüz dili
- Basitleştirilmiş Çince, Geleneksel Çince, Japonca, İspanyolca, Brezilya Portekizcesi, Almanca, Fransızca ve Rusça artık uygulamayla birlikte geliyor. Tercihler > Genel > Görüntüleme dili bölümünden birini seçip uygulamayı yeniden başlatın.
- Chickxel ilk açılışta bilgisayarınıza uyan dili seçer; aynı dilin başka bir bölgesi de buna dahildir (örneğin Portekiz Portekizcesi Brezilya Portekizcesiyle açılır).
- Bu diller hâlâ bir çeviri CSV dosyasıyla hücre hücre düzenlenebilir; bir güncellemede İngilizce metni değişen hücre, yeniden çevrilene kadar İngilizce görünür.

### Kılavuz da aynı sekiz dilde
- Web sitesindeki kılavuz ve uygulama içi kılavuz (F1) aynı sekiz dile çevrildi. Uygulama kılavuzu arayüz dilinizde, o dilde yoksa İngilizce açar.
- Kılavuzdaki menü ve düğme adları, uygulamanın o dildeki etiketleriyle aynıdır.

### Pikselden 3D'ye: yan panelleri katlama, tuval kutusu ayrı pencerede
- Pikselden 3D'ye araç çubuğunun üstündeki iki düğme, Çiz ekranındaki Dosyalar düğmesi gibi sol paneli ve palet panelini daraltır veya genişletir. Uygulama hangilerini katladığınızı hatırlar.
- Tuvaller kutusu başlığının sağındaki düğme bu kutuyu kendi küçük penceresinde açar. Pencere her zaman ana pencerenin üstünde kalır, başka bir sekmeye bakarken gizlenir ve kapatınca kutu yerine döner.
