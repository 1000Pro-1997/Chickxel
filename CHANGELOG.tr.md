# Değişiklikler

Bu dosya, CHANGELOG.md dosyasının (İngilizce asıl metin) aynı sürüm başlıklarını kullanan çevirisidir.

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
