# Değişiklikler

Bu dosya, CHANGELOG.md dosyasının (İngilizce asıl metin) aynı sürüm başlıklarını kullanan çevirisidir.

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
