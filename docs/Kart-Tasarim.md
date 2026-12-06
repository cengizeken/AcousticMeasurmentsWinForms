# Kart tasarımı ve özet şeridi

Bileşik kontrol ve sekmeleri GroupBox yerine **kartlarla** çizilir. Bu belge ortak parçaları ve nasıl ayarlanacaklarını anlatır. İlk uygulanan sekme **Test Ayarları**'dır; diğer sekmeler sırayla aynı parçalara geçecek.

![Önizleme](img/kart-onizleme.png)

*Önizleme Linux'ta (Mono) alındı. Orada ikon yazı tipi olmadığı için ikon yerine başlığın baş harfi görünür. Windows'ta Segoe MDL2 Assets ikonları çizilir.*

Parçaların hepsi `AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui` ad alanındadır ve araç kutusunda görünür.

| Parça | Ne işe yarar |
|---|---|
| `UiTheme` | Ortak renkler, yazı tipleri, kart varsayılanları; düğme / tablo / metin kutusu biçimlendiricileri |
| `CardPanel` | Başlıklı, ikonlu kart (GroupBox yerine) |
| `StatusBadge` | Yuvarlak durum rozeti (GEÇTİ, KALDI, EKSİK …) |
| `MeasurementSummaryStrip` | Özet şeridi (Tiles / Compact / StatusBar) |

## 1. Kart çerçevesi

Her kartın kendi çerçeve ayarları vardır. Boş bırakılan değer temadan gelir.

| Özellik | Değerler | Boş / varsayılan |
|---|---|---|
| `BorderColor` | herhangi bir renk | tema (açık gri) |
| `BorderDashStyle` | `Solid`, `Dash`, `Dot`, `DashDot`, `DashDotDot`, `None` | `Theme` → tema (`Solid`) |
| `BorderWidth` | px | `0` → tema (1 px) |
| `CornerRadius` | px; `0` = köşeli | `-1` → tema (10 px) |
| `Shadow` | `On`, `Off` | `Theme` → tema (açık) |
| `AccentColor`, `IconBackColor` | ikon rengi ve ikon zemini | tema vurgu rengi ve onun açığı |
| `Title`, `Subtitle`, `Icon`, `IconGlyph` | başlık, sağdaki soluk açıklama, hazır ikon, özel karakter | — |
| `HeaderTools` | başlığın sağına düğme / rozet eklenen alan | — |

Kod örnekleri:

```csharp
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui;

// Tek kart
measurement.TestSettings.DevicesCard.SetBorder(Color.SteelBlue, CardBorderStyle.Dash, 1.5f);
measurement.TestSettings.ResultCard.CornerRadius = 0;

// Test Ayarları'ndaki bütün kartlar (tasarımcıda "Kart çerçevesi" kategorisinde de var)
measurement.TestSettings.CardBorderDashStyle = CardBorderStyle.Dot;
measurement.TestSettings.CardBorderColor = Color.FromArgb(29, 158, 117);

// Bütün uygulama: tema
UiTheme.Current.CardBorderStyle = CardBorderStyle.Dash;
UiTheme.Current.CardBorderColor = Color.Gray;
UiTheme.Current.CardShadow = false;
UiTheme.NotifyChanged();          // açık kartlar ve şeritler hemen yeniden çizilir
```

Test Ayarları kartları: `ProductCard`, `CriteriaCard`, `InfoCard`, `DevicesCard`, `ResultCard`. Hepsine birden `Cards` ile erişilir.

## 2. Özet şeridi

Şerit, bileşik kontrolün en üstünde bütün sekmelerin üzerinde durur. Gösterdiği kalemler:

- Ölçüm
- Ürün
- Seri No
- Kriter
- Hazır olma
- Son sonuç

Ürün, Seri No, Kriter ve Son sonuç yalnız Test Ayarları sekmesi açıkken görünür.

**Bileşik kontrol özellikleri**

| Özellik | Varsayılan | Açıklama |
|---|---|---|
| `ShowSummaryStrip` | `true` | göster / gizle |
| `SummaryStripStyle` | `Tiles` | `Tiles` (kutucuk), `Compact` (tek satır çip), `StatusBar` (ince çubuk) |
| `SummaryStripItems` | `All` | gösterilecek kalemler (bayrak) |
| `AllowSummaryStripMenu` | `true` | operatör sağ tık menüsünü kullanabilsin |
| `SummaryStrip` | — | şeridin kendisi |

**Operatör ayarı.** Şeride ya da başlık satırına sağ tıklanınca bir menü açılır. Menüden şerit gösterilip gizlenir, biçimi ve kalemleri seçilir. Seçim `StateKey` ile saklanır ve tasarım değerinin önüne geçer. Bunu kapatmak için `AllowSummaryStripMenu = false` verin.

**Tıklama.** Ürün, Seri No, Kriter ya da Son sonuç'a tıklanınca Test Ayarları açılır. Hazır olma'ya tıklanınca hazır olma listesi açılır. Ölçüm'e tıklanınca ölçüm seçici odaklanır.

**Başka bir formda.** Şerit ayrı bir kontrol olarak her forma konabilir:

```csharp
var strip = new MeasurementSummaryStrip
{
    Dock = DockStyle.Bottom,
    StripStyle = SummaryStripStyle.StatusBar,
    Source = measurement                    // ReferenceCalibrationMeasurementControl
};
operatorForm.Controls.Add(strip);           // ör. ikinci monitördeki operatör penceresi
measurement.ShowSummaryStrip = false;       // bileşik kontroldeki şeridi kapatın (isteğe bağlı)
```

Şerit kendini kaynağın `SummaryChanged` olayıyla günceller. Kendi uygulamanız da `IMeasurementSummarySource` arayüzünü uygulayıp şeride bilgi verebilir.

## 3. Rozetler ve tablolar

- `StatusBadge` rengini metinden seçer (`AutoKind`):

  | Renk | Metinler |
  |---|---|
  | yeşil | GEÇTİ, Geçerli, HAZIR, Uygulandı |
  | turuncu | EKSİK, UYARI…, Geçerli (≤ 30 gün) |
  | kırmızı | KALDI, SÜRESİ GEÇMİŞ, HATALI, GEÇERSİZ |
  | mavi | DEĞERLENDİRİLMEDİ |

  Rengi elle vermek için `Set(metin, BadgeKind.Danger)` kullanın.
- `UiTheme.Current.StyleGrid(grid)`: tabloyu ızgara çizgisiz, açık başlıklı ve dönüşümlü satır renkli yapar.
- `UseBadgeColumn(grid, "sütun", UiTheme.KindOfText)`: o sütunu rozet olarak çizer.
- `StyleButton(button, primary)`: düz düğme yapar. Kart başına bir birincil düğme kullanın.

## 4. Yüksek DPI

Sabit piksel değerleri `UiTheme.S(px)` ile ekran ölçeğine göre büyütülür (`UiTheme.DpiScale`). Kart başlığı, şerit ve tablo satırları yükseklikleri yazı tipinden hesaplanır. Test Ayarları'nda üst iki sıra içeriğe göre boyutlanır; Cihazlar ve Son Değerlendirme kalan alanı paylaşır, yer yetmezse sekmede kaydırma çubuğu çıkar.

![%150 önizleme](img/test-ayarlari-150.png)

*%150 ölçekte Test Ayarları (Mono önizlemesi; ikonlar Windows'ta Segoe MDL2'den çizilir).*

## 5. Bilinen sınırlar

- Kart ikonları Windows 10 ve üstündeki **Segoe MDL2 Assets** yazı tipinden çizilir. Yazı tipi yoksa başlığın baş harfi çizilir.
- Koyu tema yok (S-E1: açık tema).
- Sekme başlıkları henüz standart TabControl görünümünde.
