# Chickxel'e katkıda bulunma

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

Bu belge CONTRIBUTING.md'nin (İngilizce asıl metin) çevirisidir.

Hata düzeltmeleri, çeviriler, belge düzeltmeleri ve yeni özellikler pull request olarak memnuniyetle kabul edilir.

## Başlamadan önce

| Elinizdeki | Nereye gönderilir |
|---|---|
| Bir hata, rahatsız edici bir durum ya da bir fikir | [Discord](https://discord.gg/Avw7aUVxqr) veya [Issues](https://github.com/1000Pro-1997/Chickxel/issues) (**Yardım > Chickxel hakkında…** içindeki sürümü ve işletim sisteminizi yazın) |
| Küçük bir değişiklik: yazım hatası, çeviri, açık bir hata düzeltmesi | Doğrudan pull request |
| Yeni bir özellik veya arayüz değişikliği | Önce bir issue ya da Discord mesajı; zaman harcamadan önce yaklaşım üzerinde anlaşalım |
| Bir varlık (efekt, palet, fırça vb.) | Pull request değil: uygulamadan **Çevrimiçi Yayımla** ile yükleyin |

## Pull request nasıl ele alınır

1. Depoyu fork'layın, bir dal oluşturun ve `main` dalına pull request açın.
2. CI, uygulamayı Windows, macOS ve Linux'ta derler ve testleri çalıştırır. İlk kez katkıda bulunanlarda CI, bakımcı çalıştırmayı onayladıktan sonra başlar.
3. Bakımcı her değişikliği inceler. Yalnızca bakımcı birleştirebilir ve önce değişiklik isteyebilir.
4. Pull request'ler squash merge ile tek bir commit'e birleştirilir.
5. Değişiklik günlüğünü ve sürüm notlarını bakımcı yazar. `CHANGELOG*.md` dosyalarını düzenlemeyin.

## Derleme ve test

- .NET 10 SDK gerekir.
- Göndermeden önce şu iki komut da başarılı olmalıdır:

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- Web sitesi `docs/i18n/` içinden üretilir. Oradaki bir dosyayı değiştirirseniz `python tools/build-docs.py` komutunu çalıştırın ve üretilen dosyaları da commit'leyin. `docs/` içindeki üretilmiş HTML'yi elle düzenlemeyin; kaynaktan farklıysa CI başarısız olur.
- Proje yapısı hakkında daha fazlası: [DEVELOPMENT.md](DEVELOPMENT.md) (Korece).

## Değişiklik kuralları

- **Simge olarak emoji veya sembol karakteri kullanılmaz.** Düğmeler, menüler, sekmeler ve listeler vektör simgeler kullanır. `src/Chickxel.App/VectorIcons.cs` dosyasına 24×24 çizgi simge (Lucide tarzı) ekleyin ve `Ui.Icon`, `Ui.IconButton` veya `MenuItem.Icon` ile gösterin. Yeni bir Lucide simgesi `THIRD-PARTY-NOTICES.md` dosyasına da yazılır.
- **Belgelerde ve commit mesajlarında da emoji kullanılmaz.**
- **Ayarları grup kutularında toplayın.** Bir pencere veya panelde birden çok ayar varsa, ilgili olanları tek uzun bir sütun yerine `Ui.Group(başlık, içerik)` içine koyun.
- **Genişlik × yükseklik girişi `SizeField`** (`src/Chickxel.App/SizeField.cs`) ile yapılır, iki ayrı sayı kutusuyla değil.
- **Enter yeni bir pencereyi onaylamaz.** İletişim kutularında ve ayar pencerelerinde işlemler yalnızca bir düğmeye tıklanınca gerçekleşir, Esc iptal eder.
- **Arayüz metni koda gömülmez.** Yeni metinleri `src/Chickxel.App/Localization/UiStrings.resx` (Korece) ve `UiStrings.en.resx` (İngilizce) dosyalarına ekleyin. Diğer diller isteğe bağlıdır; boş bir çeviri İngilizce görünür.
- **Platformlar arası yollar.** Yolları `Path.Combine` ile oluşturun ve yalnızca büyük/küçük harfle ayrılan dosya adları eklemeyin.
- **Satır sonlarını elle değiştirmeyin**; bunu `.gitattributes` halleder.
- **Kullanım kılavuzu içeriği** (`docs/i18n/guide*`, `src/Chickxel.App/Assets/Help/`): pull request'inizde yeniden yazmayın. Kılavuzda ne yazması gerektiğini pull request açıklamasına yazın, bakımcı günceller. Çeviri düzeltmeleri kabul edilir.

İnsanlar ve yapay zekâ ajanları için yazılmış kuralların tamamı [AGENTS.md](AGENTS.md) dosyasındadır (Korece).

## Çeviriler

- Korece ve İngilizce dışındaki diller için uygulama metinleri `src/Chickxel.App/Localization/Languages/<kod>.csv` içindedir. Her satır `anahtar, çeviri, İngilizce asıl` biçimindedir. Yalnızca çeviri sütununu değiştirin.
- `{0}` ve `{name}` gibi yer tutucuları koruyun; `{0}` ve `{1}` kelime sırasına göre yer değiştirebilir. Testler her çevirinin aynı yer tutucuları içerdiğini denetler.
- Web sitesi ve kılavuz metinleri `docs/i18n/**/*.csv` içinde, her dil için bir sütun olarak bulunur. Değiştirdikten sonra `python tools/build-docs.py` komutunu çalıştırın.
- Yeni bir dil eklemek mi istiyorsunuz? Önce bir issue'da veya Discord'da sorun.

## Lisans

Chickxel'in kaynak kodu görülebilir (source-available) ancak açık kaynak değildir. Bkz. [LICENSE](LICENSE).

Bir pull request, yama veya çeviri göndererek lisansın 5. bölümünü kabul etmiş olursunuz: katkıyı gönderme hakkınız olduğunu onaylar ve telif hakkı sahibine, katkıyı Chickxel'in bir parçası olarak veya başka bir şekilde kullanma, değiştirme, dağıtma, alt lisanslama ve yeniden lisanslama için süresiz, dünya çapında, münhasır olmayan, telif ücretsiz ve geri alınamaz bir lisans verirsiniz. **Çevrimiçi Yayımla** ile yüklenen varlıklar bunun kapsamında değildir; her varlık paketi kendi lisansını korur.

Bu çeviri İngilizce asıl metinden farklıysa İngilizce asıl metin geçerlidir.
