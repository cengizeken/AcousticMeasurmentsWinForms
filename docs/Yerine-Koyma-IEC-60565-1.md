# Yerine Koyma Yöntemi — IEC 60565-1:2020'ye Göre Hesap Akışı ve Doğrulama

> **Kapsam.** Bu belge, uygulamadaki **RVS — referans hidrofonla karşılaştırma (yerine koyma)** hesabını (`comparison-substitution@1`) **BS EN IEC 60565-1:2020** standardının ilgili maddeleriyle karşılaştırır. Ayrıca yöntemi literatürdeki çalışmalarla destekler ve örnek değerlerle adım adım hesaplar.
>
> **Örnek değerler.** Belgedeki bütün örnek sayılar elle yazılmadı. Uygulamanın kullandığı hesap çekirdeği (`ComparisonSubstitutionMethod`, C:\Repos `AcousticMeasurements.Rvs.Methods`) aynı girdilerle çalıştırılıp çıktısı alındı (§5).
>
> **Standart metni.** Standardın metni telif hakkı altındadır. Burada yalnız madde numaraları, formüller ve kısa özetler verilmiştir. Asıl metin: `C:\ReposNet48\Standarts\BS EN IEC 60565-1_2020.pdf`.
>
> **İlgili belgeler.** Uygulamanın kullanımı: [Kendi-DAQ-Surucunuzle-RVS-TVR.md](Kendi-DAQ-Surucunuzle-RVS-TVR.md) §7 ve Ek A. Geçti/kaldı kriterleri: [Test-Ayarlari.md](Test-Ayarlari.md).

---

## 0. Özet

| Konu | Sonuç |
|---|---|
| Yöntemin karşılığı | IEC 60565-1:2020 **9.2.1** ("calibrated reference hydrophone" ile karşılaştırma) ve **9.3** (yöntem gereklilikleri). Referans hidrofon, test hidrofonuyla ses alanında **aynı noktada** **değiştirilir**; standart bu işlemi "replaced" sözcüğüyle anlatır. |
| Temel formül | Standardın (21) formülü: \|M_H\| = (U_H / U_R)·\|M_R\|. Uygulama bunu dB'de M_test = M_ref + (L_test − L_ref) olarak hesaplar. İki biçim matematiksel olarak aynıdır (§2). |
| Örnek hesap | Bilinen girdilerle gerçek çekirdek, test duyarlılığını **0,000 dB** farkla geri buldu (§5.3). |
| Standartla uyum | Hesap ve ön koşulların çoğu uyumlu. **Beş açık nokta** var (§7): (1) en az 4 bağımsız tekrarın ortalaması, (2) iki referans hidrofon, (3) projektör **akımının** izlenmesi, (4) harmonik distorsiyon denetimi, (5) karmaşık empedanslı yükleme düzeltmesi. |
| Belirsizlik | Örnekte genişletilmiş belirsizlik U(k=2) = 0,57 dB. Standardın bu yöntem için verdiği tipik aralık %7–15, yani yaklaşık 0,59–1,21 dB (9.3.9). Örnek değer aralığın alt sınırında; sök-tak tekrarlanabilirliği bütçede yok ve örnekteki Tür B değerleri iyimser (§6). |

---

## 1. Yöntemin standarttaki yeri

IEC 60565-1:2020 madde 9, serbest alanda **daha önce mutlak (primer) yöntemle kalibre edilmiş bir akustik referansla** yapılan karşılaştırma kalibrasyonunu anlatır (9.1). Üç tür sayılır (9.2):

| Madde | Yöntem | Uygulamadaki karşılığı |
|---|---|---|
| 9.2.1 / 9.3 | Hidrofonun **kalibre referans hidrofonla** karşılaştırılması | **RVS — Yerine koyma** (bu belge) |
| 9.2.2 / 9.4 | Hidrofonun **kalibre referans projektörle** kalibrasyonu | RVS — Bilinen projektör |
| 9.2.3 | Projektörün **kalibre referans hidrofonla** kalibrasyonu | TVR |

9.2.1'in özeti şöyle:

- Yardımcı bir projektörün oluşturduğu ses alanı, akustik uzak alandaki bir noktada önce kalibre referans hidrofonla ölçülür.
- Sonra referansın **yerine** test hidrofonu konur.
- İki hidrofonun açık devre gerilimlerinin oranı, serbest alan duyarlılıklarının oranına eşittir.
- **Projektörün kalibre olması gerekmez.** Yalnız kalibrasyon süresince kararlı kalması gerekir.

> **Not.** Düşük frekans standardı IEC 60565-2:2019, kuplör (basınç alanı) karşılaştırmasında (10.4.1) iki dönüştürücünün kuplöre **aynı anda** konmasını ister ve "yerine koyma" işlemini kabul etmez; gerekçesi kuplör hacminin değişmemesidir. Serbest alanda (60565-1, 9.2.1) ise sırayla yerine koyma standart yöntemdir. Uygulamamız serbest alan yöntemini kullanır.

Literatürde de aynı tanım geçer. ANSI/ASA S1.20-2012'ye dayanan anlatımlarda yöntem şöyle özetlenir: kalibre referans hidrofon, test hidrofonu kaldırılmış olsaydı onun referans merkezinin bulunacağı noktadaki bozulmamış serbest alanı ölçer [3, 12]. NPL'nin akredite hizmetleri arasında da bu yöntem var: 1 kHz–1 MHz aralığında, NPL tank tesislerinde karşılaştırma yöntemiyle serbest alan hidrofon kalibrasyonu [11].

---

## 2. İlke ve formülün türetilmesi

### 2.1 Standart formül

9.3.6'ya göre test hidrofonunun duyarlılık modülü şöyle hesaplanır:

```
        U_H
|M_H| = ─── · |M_R|                                    (21)
        U_R
```

| Simge | Anlamı |
|---|---|
| U_H | test hidrofonunun açık devre gerilimi |
| U_R | referans hidrofonun açık devre gerilimi |
| M_R | referans hidrofonun bilinen duyarlılığı |

İki gerilim **aynı ölçüyle** ifade edilmelidir: ikisi de tepe değer ya da ikisi de RMS (9.3.5).

### 2.2 Projektör ve mesafe neden sadeleşir

Uzak alanda, projektörden d uzaklıktaki noktada basınç p = S_V·V_sürüş·d₀/d·e^(−αd) olur:

- S_V: projektörün gerilime göre iletim duyarlılığı,
- d₀ = 1 m,
- α: emilim katsayısı.

Her hidrofon bu basınçtan U = M·p gerilimini üretir. **Aynı noktada** ve **aynı sürüşle** ölçülen iki koşunun oranı alınınca S_V, d ve α kısaltılır:

```
U_H     M_H · S_V · V · d₀/d · e^(−αd)     M_H
───  =  ──────────────────────────────  =  ───
U_R     M_R · S_V · V · d₀/d · e^(−αd)     M_R
```

Bu yüzden yöntem için projektör kalibrasyonu gerekmez. Mesafe ve emilim yalnız iki koşu arasında aynı kaldıkları sürece önemsizdir.

### 2.3 Uygulamadaki biçim (dB)

Uygulama her pulse için şu adımları izler:

```
U_uç   = U_çıkış / G                                  (preamp/filtre kazancı, o koşunun kendi değeri)
L      = 20·lg(U_uç / V_sürüş) + ΔL_yük               (sürüşe normalize seviye, dB)
L̄      = medyan(L)  (frekans başına geçerli pulse'lar)
M_test = M_ref + (L̄_test − L̄_ref)                    (dB re 1 V/µPa)
```

Bu biçim (21) ile aynıdır, ama üç ek terim taşır:

| Terim | Ne yapar | Standarttaki dayanak |
|---|---|---|
| G (zincir kazancı) | Ölçülen gerilimi hidrofon ucuna indirger. Böylece iki koşu farklı kazançla alınabilir. | 6.3.1: mutlak kanal kullanılıyorsa kazanç kalibre olmalıdır. Aynı kanal ve yalnız oran kullanılıyorsa kalibrasyon gerekmez, ama doğrusallık bilinmelidir (9.3.5 Not 1). |
| V_sürüş ile bölme (`RatioMode.DriveNormalized`, varsayılan) | İki koşu arasında amfi ya da üreteç seviyesindeki kaymayı siler. | 9.3.5: koşular arasında kaynak kararlılığının **denetlenmesi** istenir (akım ölçülerek). Normalize etmek bu denetimden daha güçlü bir önlemdir; farkı için §7'ye bakın. |
| ΔL_yük | Kablo ya da giriş kapasitansının yüklemesini düzeltir, açık devre gerilimine ulaştırır. | 6.3.3, 6.3.4 ve Ek C formül (C.6): M_L = M_0·C_H/(C_H + C_L). Düzeltme dB olarak 20·lg((C_H + C_L)/C_H). |

`RatioMode.RawVoltage` seçilirse V_sürüş ile bölme yapılmaz. Bu, standardın yalın (21) formülüdür; bu durumda iki koşudaki sürüşün aynı olduğu **varsayılır**.

---

## 3. Kurulum ve ölçüm sırası

![Kurulum](img/yerine-koyma-kurulum.svg)

```mermaid
sequenceDiagram
    autonumber
    actor Op as Operatör
    participant K as Bileşik kontrol (Yerine Koyma)
    participant D as DAQ / ölçüm
    participant H as Hesap çekirdeği
    Op->>K: Oturum aç (RVS · Yerine koyma)
    Note over K: Hazır olma: referans hidrofon kalibrasyonu, bant, geometri, reçete
    Op->>D: Adım 1 — referans hidrofon noktada, ölçümü başlat
    D-->>K: Koşu kaydı (rol: referans) + V_hyd, V_sürüş, G, kalite
    Op->>Op: Referansı sök, test hidrofonunu AYNI noktaya ve yönelime tak
    Op->>D: Adım 2 — test ölçümü (aynı sinyal planı ve reçete)
    D-->>K: Koşu kaydı (rol: test)
    Op->>K: Sonucu hesapla
    K->>H: ref + test koşuları, M_ref(f), yükleme, belirsizlik girdileri
    H-->>K: M_test(f), U(k=2), HATALI gerekçeleri, uyarılar
    K-->>Op: Sonuç penceresi · geçti/kaldı · kalibrasyon dosyası (.json)
```

Standardın sırası da aynıdır: önce referans hidrofonla ölçüm, sonra yerine test hidrofonu (9.2.1). Ölçümden önce şunlar sağlanmalıdır:

- dönüştürücüler suya alıştırılmış ve ıslatılmış olmalı (7.1, 7.2; 9.3.3),
- bağlama ve hizalama gereklilikleri karşılanmalı (5.6.3, 5.6.4).

---

## 4. Ön koşullar — standart gereklilikleri ve örnek değerler

9.3.1'e göre bütün ölçümlerde üç alan koşulu sağlanmalıdır:

- **serbest alan** (5.2),
- **uzak alan** (5.3),
- **kararlı durum** (5.4).

Aşağıdaki örnekler standardın Ek E'deki tank boyutlarını kullanır: 6 m uzunluk × 6 m genişlik × 5 m derinlik, ses hızı c = 1482 m/s. Dönüştürücüler tank ekseninde ve orta derinliktedir.

### 4.1 Serbest alan: yankısız süre (5.2.2, Ek E formül E.1)

Tone-burst sinyalinde, yansımanın gelişi direkt sinyalden **sonra** olmalıdır. Bunun için dönüştürücülerin sınırlara uzaklığı yeterli seçilir (5.2.2). Yansımaların direkt sinyale göre gecikmeleri:

```
T₁ = (l − d)/c              uç duvarlar
T₂ = 2d/c                   dönüştürücüler arası
T₃ = (√(b² + d²) − d)/c     yan duvarlar
T₄ = (√(h² + d²) − d)/c     taban ve su yüzeyi
```

| d | T₁ | T₂ | T₃ | T₄ | Yankısız süre (en küçük) |
|---|---|---|---|---|---|
| 1,0 m | 3,37 ms | **1,35 ms** | 3,43 ms | 2,77 ms | **1,35 ms** |
| 2,0 m | 2,70 ms | 2,70 ms | 2,92 ms | **2,28 ms** | **2,28 ms** |

**Doğrulama.** d = 2 m için hesaplanan 2,28 ms, standardın aynı tank için verdiği "yaklaşık 2,25 ms" değeriyle uyuşuyor (Ek E.2).

**Uygulamada.** Reçete yankısız pencereyi uygular:

- `ReflectionDelaySource`: geometri ya da elle girilen değer,
- `ReflectionSafetyMarginUs`: varsayılan 50 µs,
- `RequireReflectionFreeForValid = true`.

Pencere ilk yansımaya taşan pulse **geçersiz** sayılır.

### 4.2 Uzak alan (5.3, formül 9 ve 10)

İki koşul birlikte sağlanmalıdır:

```
d > K_f · (D₁²/λ + D₂²/λ)        (9)     K_f ≥ 1,3  → küresel yayılım hatası < 0,2 dB
d > 5·D₁  ve  d > 5·D₂           (10)
```

Örnek: projektörün etkin boyutu D₁ = 10 cm, hidrofonunki D₂ = 5 cm, K_f = 1,3.

| f | λ | (9) terimi | (10) | Gereken en küçük d |
|---|---|---|---|---|
| 5 kHz | 29,6 cm | 0,055 m | 0,50 m | 0,50 m |
| 20 kHz | 7,4 cm | 0,219 m | 0,50 m | 0,50 m |
| 40 kHz | 3,7 cm | 0,439 m | 0,50 m | 0,50 m |
| 100 kHz | 1,5 cm | **1,096 m** | 0,50 m | **1,10 m** |

**Sonuç:** d = 1 m ile bu çift en çok yaklaşık **91 kHz**'e kadar kullanılabilir. Daha yukarısı için mesafe büyütülmeli ya da daha küçük bir projektör kullanılmalıdır.

**Yerine koyma için not.** Aynı noktada karşılaştırmada daha kısa mesafe de kabul edilebilir (9.3.2 Not). Bunun koşulu, iki hidrofonun aynı basınca maruz kalması ve basınç gradyanına duyarlı olmamasıdır: yapıca çok benzer olmaları ya da ikisinin de dalga boyundan küçük olması gerekir.

### 4.3 Kararlı durum (5.4)

Analiz penceresi, direkt sinyalin gelişinden en az **Q periyot** sonra başlamalıdır. Burada Q, projektörün ana rezonansının kalite faktörüdür.

![Zaman penceresi](img/yerine-koyma-zaman-penceresi.svg)

Örnek: Q = 5, rezonans 30 kHz. Geçici süre 5/30 kHz ≈ 0,17 ms olur. d = 1 m'de yankısız süre 1,35 ms olduğundan analiz için kalan süre yaklaşık 1,18 ms'dir:

| f | Kalan kararlı periyot |
|---|---|
| 5 kHz | ≈ 5,9 |
| 10 kHz | ≈ 11,8 |
| 1 kHz | < 1,4 → **ölçülemez** |

1 kHz'in ölçülememesi, standardın düşük frekans sınırı uyarısıyla da uyumludur (5.8.2 Not 1).

**Uygulamada.** `RecipeSuitability`, darbe genişliğinde (PW) kararlı bölge için gereken periyot sayısı ve uç payı yoksa o frekansı ölçümden **önce** "kesin geçersiz" sayar. Örneğin `RxConsecutiveStableCycles = 4` ve `EndGuardCycles = 1` iken, PW 1 ms ve 1 kHz için şu mesaj üretilir: "PW 1 ms = 1 periyot; kararlı bölge için 4 + uç payı 1 gerekli".

Standart, projektörün Q değerine göre bir **bekleme süresi** tanımlar. Uygulama ise alınan (RX) sinyalde **ardışık kararlı periyotları** arar. İkisinin amacı aynıdır: geçici bölgeyi dışarıda bırakmak. Uygulamanın denetimi doğrudan ölçülen sinyale bakar.

### 4.4 Diğer gereklilikler

| Gereklilik | Madde | Standardın istediği | Uygulamada |
|---|---|---|---|
| Mesafe bilgisi | 5.6.5 | %2'den iyi belirsizlik. Raporda belirtilmeli. | Geometri mesafesi her koşuda kaydedilir. Referans ile test arasındaki fark denetlenir: varsayılan **10 mm**, aşılırsa nokta HATALI. TOF farkı 30 mm üstündeyse uyarı. |
| Sinyal türü | 6.1, 9.3.4 | Sürekli sinüs ya da tone-burst | Tone-burst (Signal Editor pulse planı). Her iki koşuda aynı plan. |
| SNR | 6.3.5 | Ölçülen basınç gürültüden en az **6 dB** büyük | `MinSnrDb` = **20 dB** (daha sıkı) |
| Çapraz karışma | 6.3.6 | Sürekli sinyalde ≥ 40 dB aşağıda. Burst'te akustik sinyalle örtüşmemeli. | Otomatik denetim yok. Yankısız pencere, sürüş bittikten sonra başlıyorsa örtüşme olmaz. |
| Yansıma girişimi | 5.9 | Sinyalden en az 30 dB aşağıda | Zaman penceresiyle yansıma dışarıda bırakılır (§4.1). Frekans yanıtında periyodik dalgalanma görülürse yansıma şüphesi vardır (5.9 Not 2). |
| Aynı ölçü | 9.3.5 | İki gerilim aynı biçimde (tepe ya da RMS) | Aynı reçete ve aynı genlik kestirimi her iki koşuda kullanılır. |
| Yükleme | 6.3.3, 6.3.4, Ek C | Açık devre gerilimine düzeltme | Pasif hidrofonda kapasitif düzeltme (C.6). Dahili ön yükselteçli hidrofonda düzeltme yok (6.3.7). |
| Referans bandı | 9.3.6 (dolaylı) | M_R'nin geçerli olduğu aralık | `RequireReferenceInBand = true`: bant dışı frekans HATALI. |
| Distorsiyon | 9.3.8 | Harmonikler denetlenmeli, ideal olarak temel frekansın **10 dB** altında | **Yok** (§7) |

---

## 5. Hesap akışı ve örnek hesap

### 5.1 Akış

```mermaid
flowchart TD
    A["Referans koşusu<br/>results.json"] --> R1
    B["Test koşusu<br/>results.json"] --> T1
    subgraph P1 ["Pulse düzeyi — her koşu için"]
      R1["Pulse oku: U_çıkış, G, V_sürüş, kalite, TOF"] --> Q1{"Kalite geçerli mi?<br/>SNR ≥ 20 dB, yankısız, kararlı,<br/>U > 0, G > 0, V_sürüş > 0"}
      T1["Pulse oku"] --> Q1
      Q1 -- hayır --> X1[Reddedilir<br/>gerekçe gruba yazılır]
      Q1 -- evet --> L1["U_uç = U_çıkış / G<br/>L = 20·lg(U_uç / V_sürüş) + ΔL_yük"]
    end
    L1 --> G1["Frekansa göre grupla<br/>tolerans: max(1 Hz, %0,1·f)"]
    G1 --> G2["Grup seviyesi L̄ = medyan(L)<br/>s = örnek std, n"]
    G2 --> M1{Test frekansına<br/>eşleşen referans grubu var mı?}
    M1 -- hayır --> H1[HATALI: eşleşen frekans yok]
    M1 -- evet --> M2{f referans<br/>kalibrasyon bandında mı?}
    M2 -- hayır --> H2[HATALI: bant dışı]
    M2 -- evet --> M3{Konum farkı ≤ 10 mm?}
    M3 -- hayır --> H3[HATALI: konum farkı]
    M3 -- evet --> C1["M_ref(f): kalibrasyon dosyasından,<br/>log-frekansta ara değer"]
    C1 --> C2["M_test = M_ref + (L̄_test − L̄_ref)"]
    C2 --> U1["Belirsizlik bütçesi<br/>u_c = √Σuᵢ² , U = k·u_c (k=2)"]
    U1 --> O["Sonuç: M_test(f) ± U<br/>+ geçti/kaldı kriteri + kalibrasyon dosyası"]
```

### 5.2 Örnek girdiler

Örnek senaryo:

| Girdi | Değer |
|---|---|
| Frekanslar | 5, 10, 20, 40, 150 kHz |
| Pulse sayısı | her frekans ve her koşu için 5 |
| Pulse'lar arası dalgalanma | ±%0,3 |
| Konum | ref 1,000 m · test 1,004 m (fark 4 mm < 10 mm) |
| Su sıcaklığı | ref 20,1 °C · test 20,4 °C (fark 0,3 °C < 1 °C) |
| Referans hidrofon | dahili ön yükselteçli, yükleme düzeltmesi yok. Kalibrasyon bandı 1–100 kHz. Sertifika belirsizliği U = 0,5 dB (k = 2). |
| Referans zinciri | harici kazanç G_ref = 10 (20 dB). V_sürüş = 100 V. |
| Test hidrofonu | pasif. C_H = 4 nF, 10 m ek kablo × 100 pF/m = 1 nF, giriş 100 pF. |
| Test zinciri | G_test = 1. V_sürüş = **98 V**, yani referans koşusundan %2 düşük; amfi kayması bilerek eklendi. |
| 40 kHz | test koşusunun bütün pulse'ları "SNR 14 dB < 20 dB" kalitesiyle işaretlendi |
| Test hidrofonunun "gerçek" duyarlılığı | −200,0 / −199,6 / −201,0 / −202,0 / −205,0 dB re 1 V/µPa (bu değerler yalnız sonucu sınamak için kullanıldı; hesaba girmedi) |
| Projektör ve mesafe | 0,50 / 0,80 / 0,60 / 0,30 / 0,10 Pa/V (**hesaba girmez**, sadeleşir) |

Ölçülen gerilimler (her frekansın ilk pulse'ı; seviye hesabında pulse'ların **medyanı** kullanılır, §5.3):

| f | p_ref | U_açık,ref | U_çıkış,ref (G=10) | p_test | U_açık,test | U_yüklü,test | U_çıkış,test (G=1) |
|---|---|---|---|---|---|---|---|
| 5 kHz | 50,00 Pa | 2,8117 mV | 28,117 mV | 48,95 Pa | 4,8951 mV | 3,8393 mV | 3,8393 mV |
| 10 kHz | 80,00 Pa | 4,3963 mV | 43,963 mV | 78,32 Pa | 8,2013 mV | 6,4324 mV | 6,4324 mV |
| 20 kHz | 60,00 Pa | 3,1488 mV | 31,488 mV | 58,74 Pa | 5,2353 mV | 4,1061 mV | 4,1061 mV |

Düzeltme terimleri:

- Test yükleme düzeltmesi: ΔL_yük = 20·lg((4 + 1 + 0,1)/4) = **+2,110 dB**.
- Sürüş oranı: 20·lg(98/100) = **−0,175 dB**.

### 5.3 Adım adım (10 kHz)

| Adım | Referans | Test |
|---|---|---|
| U_uç = U_çıkış / G (medyan pulse) | 43,963/10 = 4,3963 mV | 6,4388/1 = 6,4388 mV |
| 20·lg(U_uç / V_sürüş) | 20·lg(4,3963e-3/100) = −87,138 dB | 20·lg(6,4388e-3/98) = −83,648 dB |
| + ΔL_yük | 0 | +2,110 dB |
| **L̄** | **−87,138 dB** | **−81,538 dB** |
| ΔL = L̄_test − L̄_ref | | **+5,600 dB** |
| M_ref(10 kHz) | −205,200 dB | |
| **M_test** | | **−205,200 + 5,600 = −199,600 dB** |

### 5.4 Çekirdeğin çıktısı (bütün frekanslar)

| f | M_ref (dB) | L̄_ref | L̄_test | ΔL | **M_test** | Gerçek | Fark | n ref/test | s ref/test (dB) | U (k=2) | Durum |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 5 kHz | −205,000 | −91,021 | −86,021 | 5,000 | **−200,000** | −200,0 | 0,000 | 5/5 | 0,014/0,019 | 0,57 dB | geçerli |
| 10 kHz | −205,200 | −87,138 | −81,538 | 5,600 | **−199,600** | −199,6 | 0,000 | 5/5 | 0,014/0,019 | 0,57 dB | geçerli |
| 20 kHz | −205,600 | −90,037 | −85,437 | 4,600 | **−201,000** | −201,0 | 0,000 | 5/5 | 0,014/0,019 | 0,57 dB | geçerli |
| 40 kHz | −206,300 | −96,758 | — | — | — | −202,0 | — | 5/0 | — | — | **HATALI**: test: geçerli pulse yok (edinim: SNR 14 dB < 20 dB) |
| 150 kHz | — | −109,000 | −105,000 | 4,000 | — | −205,0 | — | 5/5 | — | — | **HATALI**: frekans referans hidrofon kalibrasyon bandı dışında |

Gözlemler:

1. **Projektör, mesafe ve kazanç farkı sonucu etkilemedi.** Farklı projektör çıkışları (0,3–0,8 Pa/V), farklı zincir kazançları (20 dB / 0 dB) ve 4 mm konum farkı varken bilinen duyarlılık tam olarak geri bulundu. Bu, §2.2'deki sadeleşmenin sayısal doğrulamasıdır.
2. **Sürüş normalizasyonu %2'lik amfi kaymasını sildi.** Aynı veri `RatioMode.RawVoltage` ile hesaplanınca, yani standardın yalın (21) formülüyle, sonuç **0,175 dB** sapıyor: 5 kHz'de −200,175, 10 kHz'de −199,775, 20 kHz'de −201,175. Yalın formül kullanılıyorsa sürüşün iki koşuda aynı kaldığı **denetlenmelidir**; 9.3.5'in istediği de budur.
3. **Bozuk noktalar sessizce kaybolmuyor.** Kalite (SNR) ve bant dışı nedenleriyle HATALI olan noktalar gerekçesiyle tabloda kalıyor.

---

## 6. Belirsizlik

### 6.1 Bütçe (10 kHz örneği)

Bileşenler standart belirsizlik olarak, dB cinsinden girilir. Birleşik belirsizlik kareler toplamının köküdür (RSS). Genişletilmiş belirsizlik U = k·u_c, k = 2.

| Bileşen | Tür | uᵢ (dB) | Ek F maddesi |
|---|---|---|---|
| Referans hidrofon kalibrasyonu (sertifika 0,5 dB / k=2) | B | 0,250 | 6 |
| Tekrarlanabilirlik — referans (s/√n, n=5) | A | 0,006 | F.2 |
| Tekrarlanabilirlik — test (s/√n, n=5) | A | 0,009 | F.2 |
| Konumlandırma / yerine koyma | B | 0,100 | 17, 18, 19 |
| Zincir kazancı kalibrasyonu | B | 0,050 | 21, 22 |
| Ortam / sıcaklık | B | 0,050 | 9, 29 |
| Elektriksel yükleme düzeltmesi | B | 0,050 | 27 |
| M_ref frekans ara değeri | B | 0,020 | (6 ile birlikte) |
| Edinim doğrusallığı / genlik kestirimi | B | 0,030 | 24 |
| **u_c** | | **0,285** | |
| **U (k = 2)** | | **0,57 dB** | |

### 6.2 Standartla karşılaştırma

- **Toplama yöntemi.** Ek F.4 bileşenlerin doğrusal biçimde (yüzde olarak) toplanmasını önerir. Bileşenler 1 dB'den çok küçükse dB ile toplamanın anlamlı bir hata getirmediğini belirtir (F.4 Not 2). Bütçemizdeki en büyük bileşen 0,25 dB olduğu için dB ile RSS uygundur.
- **Beklenen düzey.** 9.3.9, iyi uygulamada bu yöntemle %95 güvende **%7–15**, yani **0,59–1,21 dB** genişletilmiş belirsizliğe ulaşılabileceğini söyler. Örneğimizdeki 0,57 dB alt sınırın hemen altında. Bunun nedeni **tekrarlanabilirlik bileşeninin eksik** olmasıdır:
  - Uygulama tekrarlanabilirliği **bir koşu içindeki pulse'ların** dağılımından alır (örnekte s ≈ 0,02 dB).
  - Standart ise hidrofonların **sudan çıkarılıp yeniden takıldığı** en az 4 bağımsız tekrar ister (9.3.7, F.2). Böyle tekrarlarda iyi koşullarda bile standart sapma yaklaşık **%1 ≈ 0,09 dB** olur (9.3.7 Not 2).
  - Tek bir sök-tak ölçümü için bu değer (0,087 dB) bütçeye eklenince u_c ≈ 0,298 dB ve U ≈ 0,60 dB olur. Dört tekrarın ortalaması alınırsa katkı 0,087/√4 ≈ 0,044 dB'ye iner ve U ≈ 0,58 dB olur.
  - Yani tekrar bileşeni sonucu az değiştirir; asıl belirleyici, **referans sertifikasının belirsizliğidir** (örnekte 0,5 dB, k = 2). Bütçenin standardın aralığına göre düşük çıkması, örnekteki diğer Tür B değerlerinin iyimser seçildiğini de gösterir. Gerçek bütçede konumlandırma, kazanç ve ortam bileşenleri tesisin kendi ölçümleriyle belirlenmelidir.
- **Ek F'de olup bütçede ayrı kalem olmayanlar.** Referansın son kalibrasyondan bu yana kararsızlığı (madde 8) ve yardımcı projektörün kısa süreli kararsızlığı (madde 7) bütçede ayrı kalem değil. İkisi `RvsUncertaintyInputs.Additional` ile eklenebilir. Madde 7, sürüş normalizasyonuyla büyük ölçüde azalır; ama projektörün kendi duyarlılığının değişmesi, örneğin ısınmayla, normalizasyonla giderilmez.

### 6.3 Literatürdeki ölçek

- **NRL (1973).** Underwater Sound Reference Division, karşılaştırma yöntemiyle çalışan tesisleri resiprosite değerlerine karşı sınadı. Sapmalar genellikle %95 güvenle ±0,3 dB'nin altındaydı; ±0,6 dB'lik bir aralık "gerçek" değerleri %95 güvenle kapsıyordu [6]. Tekrardan tekrara en büyük sapma sistemlere göre yaklaşık 0,3–0,7 dB'di [6].
- **Uluslararası anahtar karşılaştırma (2006).** Referans hidrofonların kalibrasyonunu sağlayan primer standartlar arasındaki uyum, 1–500 kHz'de genellikle ±0,5 dB'lik bir bant içinde kalmıştır [7]. Yerine koyma sonucunun belirsizliğinde en büyük payı bu referans belirsizliği taşır (Ek F madde 6).
- **COOMET (2011).** Karşılaştırma yöntemi de dahil olmak üzere farklı yöntemler kullanıldığında iki hidrofonun katılımcılar arasındaki en büyük duyarlılık farkı 0,36 dB oldu [9].

Örneğimizin 0,57–0,60 dB'lik genişletilmiş belirsizliği bu ölçeklerle aynı büyüklüktedir. Gerçek bir kalibrasyonda tesisin kendi Tür B değerleriyle daha büyük çıkması beklenir.

---

## 7. Uygunluk değerlendirmesi

| # | Gereklilik | Madde | Uygulama | Durum | Öneri |
|---|---|---|---|---|---|
| 1 | Oran formülü (21) ve aynı ölçü | 9.3.5, 9.3.6 | dB biçiminde birebir. Aynı reçete. | ✅ Uyumlu | — |
| 2 | Serbest alan: yankısız pencere | 5.2.2, 6.3.2 | Reçete yankısız pencere; taşan pulse geçersiz | ✅ Uyumlu | Geometriden gecikme (`ReflectionDelaySource = Geometry`) tercih edilmeli |
| 3 | Uzak alan | 5.3 | Denetim yok; kurulum operatöre bırakılmış | ⚠️ Kısmen | Hazır olma listesine (9)/(10) denetimi eklenebilir (D₁, D₂, d, f'den) |
| 4 | Kararlı durum | 5.4 | RX'te ardışık kararlı periyot + uç payı; reçete ölçümden önce denetler | ✅ Uyumlu (eşdeğer) | — |
| 5 | Mesafe ölçümü ve rapor | 5.6.5 | Geometri + TOF kaydı; ref/test farkı ≤ 10 mm | ✅ Uyumlu | Mesafe kalibrasyon dosyasına da yazılmalı |
| 6 | SNR | 6.3.5 | ≥ 20 dB (standart ≥ 6 dB) | ✅ Daha sıkı | — |
| 7 | Yükleme düzeltmesi | 6.3.3, 6.3.4, Ek C | Kapasitif (C.6). Dahili ön yükselteçte yok (6.3.7). | ⚠️ Kısmen | Rezonansa yakın frekanslarda karmaşık empedanslı düzeltme (C.1, C.4, C.5) gerekir; şu an yok |
| 8 | Zincir kazancı | 6.3.1, 9.3.5 Not 1 | Her koşu kendi kalibre kazancıyla; aynı kanal zorunlu değil | ✅ Uyumlu | Mümkünse iki koşuda aynı kanal ve kazanç kullanılmalı; böylece madde 22 bileşeni düşer |
| 9 | Kaynak kararlılığı: **projektör akımı** | 9.3.5 | Sürüş **gerilimi** ile normalize; akım ölçülmüyor | ⚠️ Kısmen | Akım probu ya da seri direnç kanalı eklenmeli (6.4). En azından V_sürüş farkı belirli bir eşiği (ör. %5) aşınca uyarı verilmeli. |
| 10 | **≥ 4 bağımsız tekrar (sök-tak), ortalama** | 9.3.7, F.2 | Her test koşusu tek bir referans koşusuyla ayrı hesaplanıyor; koşular arası ortalama ve standart sapma yok | ❌ Eksik | Oturumda N tekrarın ortalaması ve s'si hesaplanmalı; s bütçeye Tür A olarak girmeli |
| 11 | Tekrarlarda farklı mesafe | 9.3.2, 9.3.7 Not 1 | Desteklenmiyor (konum farkı HATALI sayılır) | ❌ Eksik | Ref/test çifti aynı konumda kalmalı; ama tekrarlar farklı mesafelerde yapılabilmeli |
| 12 | **İki referans hidrofon** | 9.3.7, 9.3.8 | Oturumda tek referans | ❌ Eksik | İkinci referansla yapılan tekrarlar karşılaştırılmalı; fark referans kararlılığının göstergesidir |
| 13 | **Distorsiyon (harmonik) denetimi** | 9.3.8 Not 1 | Yok | ❌ Eksik | FFT'den 2. ve 3. harmonik seviyesi hesaplanmalı; temel frekansın 10 dB altında değilse uyarı verilmeli |
| 14 | Doğrusallık | 9.3.8, 6.3.1 | Belirsizlik girdisi (`AcquisitionStdDb`) | ⚠️ Kısmen | İki sürüş seviyesinde ölçüp oranın değişmediği denetlenebilir |
| 15 | Çevre koşulları | 9.3.8 Not 2, F madde 9 | Ref/test sıcaklık farkı 1 °C'yi aşarsa uyarı | ⚠️ Kısmen | Referansın kalibre edildiği sıcaklık ve derinlikle karşılaştırma yapılmalı |
| 16 | Referans bandı ve ara değer | — | Bant dışı HATALI; ara değer belirsizliği bütçede | ✅ Uyumlu | — |
| 17 | Belirsizlik raporu | 9.3.9, Ek F | u_c, U(k=2), bileşenler | ✅ Uyumlu | 10 tamamlanınca Tür A bileşeni sök-tak tekrarlarından gelir; Ek F madde 7 ve 8 ayrı kalem olarak eklenmeli |

**Değerlendirme.** Hesabın kendisi (oran formülü, sadeleşmeler, kazanç ve yükleme düzeltmeleri) standartla uyumludur ve örnekte sayısal olarak doğrulandı. Eksikler **hesapta değil**, standardın sonucun güvenilirliği için istediği **süreç adımlarındadır**: tekrar, ikinci referans, akım izleme ve distorsiyon denetimi. Bunlar tamamlanmadan üretilen sonuç "tek ölçüm" sayılmalı, bildirilen belirsizlik de iyimser kabul edilmelidir.

---

## 8. Literatürle karşılaştırma

- **Yöntemin tanımı.** ANSI/ASA S1.20 ve IEC 60565'e dayanan anlatımlar yöntemi aynı biçimde tanımlar: referans hidrofon, test hidrofonunun referans merkezinin bulunacağı noktadaki bozulmamış alanı ölçer [3, 12]. Uygulamamızın "aynı nokta, aynı yönelim" koşulu ve 10 mm konum toleransı bunun pratik karşılığıdır.
- **SNR ve çapraz karışma.** NRL raporunun önerileri: gürültü sapmasını 0,05 dB'nin altında tutmak için SNR'nin 20 dB'nin üstünde olması ve çapraz karışmanın sinyalin yaklaşık 40 dB altında tutulması [6]. Uygulamanın varsayılan `MinSnrDb = 20 dB` değeri bu öneriyle aynıdır.
- **Tekrar.** Aynı rapor kalibrasyonların tekrarlanıp ortalanmasını önerir. Ancak tekrar, belirsizlik aralığını yalnız ölçüm sapmasızsa daraltır [6]. Bu, standardın 9.3.7'deki bağımsız tekrar ve iki referans önerisiyle örtüşür (§7 madde 10, 12).
- **Mesafe.** NRL, mesafenin donanımın tepesinden değil, asılı dönüştürücülerin derinliğinde ölçülmesini önerir ve mesafe hatasını olası başlıca hata kaynaklarından biri olarak gösterir [6]. Yerine koymada mesafe sadeleşir, ama ref/test **konum farkı** sadeleşmez. Bu nedenle uygulama bu farkı denetler.
- **Uzatma kablosu düzeltmesi.** Standardın Ek C'si Hayman ve diğerlerinin (2007) yöntemine dayanır [10] (standart kaynakçası [23]). Uygulamadaki kapasitif düzeltme bunun alçak frekans sınır durumudur (C.6).
- **Laboratuvar uygulaması.** NPL karşılaştırma yöntemini 1 kHz–1 MHz serbest alan kalibrasyonunda akredite hizmet olarak sunar [11]. Uluslararası anahtar karşılaştırmalar (CCAUV.W-K1, CCAUV.W-K2) [7, 8] referans hidrofonların primer kalibrasyonunun tutarlılığını gösterir. Yerine koyma bu primer kalibrasyonun izlenebilirliğini test hidrofonuna taşır.

---

## 9. Kaynakça

**Standartlar**

1. BS EN IEC 60565-1:2020. *Underwater acoustics — Hydrophones — Calibration of hydrophones — Part 1: Procedures for free-field calibration of hydrophones.* Kullanılan maddeler: 5.2–5.9, 6.1–6.4, 9.1–9.3, Ek C, Ek E, Ek F.
2. BS EN IEC 60565-2:2019. *Underwater acoustics — Hydrophones — Calibration of hydrophones — Part 2: Procedures for low frequency pressure calibration.* Madde 10.4.1.
3. ANSI/ASA S1.20-2012. *Procedures for Calibration of Underwater Electroacoustic Transducers.* (60565-1 kaynakçası [3])
4. ISO/IEC Guide 98-3 (GUM:1995) / JCGM 100:2008. *Uncertainty of measurement — Part 3.* (60565-1 kaynakçası [43])

**Kitaplar ve makaleler**

5. Bobber, R. J. *Underwater Electroacoustic Measurements.* Peninsula Press, 1988. (60565-1 kaynakçası [4])
6. Blue, J. E. *Evaluation of Precision and Accuracy in the Calibration of Hydrophones.* NRL Report 7571, Naval Research Laboratory, USRD, 1973. https://apps.dtic.mil/sti/pdfs/AD0758356.pdf
7. Robinson, S. P. ve diğ. An international key comparison of free-field hydrophone calibrations in the frequency range 1 to 500 kHz. *J. Acoust. Soc. Am.* 120(3), 1366–1373, 2006. (60565-1 kaynakçası [10]) https://eprintspublications.npl.co.uk/3649/
8. Robinson, S. P., Harris, P. M., Ford, B., Ablitt, J. *Key Comparison CCAUV.W-K2: Calibration of Hydrophones in the Frequency Range 250 Hz to 500 kHz.* NPL Report AC 20, 2022. https://www.bipm.org/documents/20126/78017908/CCAUV.W-K2.pdf/84e7a34d-2095-8cda-0859-17a5ae9ab769
9. Chen, Y., Isaev, A. E. ve diğ. COOMET Pilot Comparison 473/RU-a/09: Comparison of hydrophone calibrations in the frequency range 250 Hz to 200 kHz. *Metrologia* 48, Tech. Suppl. 09004, 2011. https://www.bipm.org/documents/20126/44564570/RU-a-09.pdf/8bf246ef-3063-e0a8-c6b9-867ea7c481bc
10. Hayman, G., Gélat, P. N., Moore, G. R., Wells, G. O., Robinson, S. P. A method for correcting the complex electrical impedance and open-circuit sensitivity of a hydrophone for the effect of added extension cable. *Meas. Sci. Technol.* 18, N47–N52, 2007. (60565-1 kaynakçası [23])
11. National Physical Laboratory. Hydrophone calibration services. https://www.npl.co.uk/products-services/underwater-acoustics/hydrophone-calibration
12. US Patent 12422587 (NUWC). *System and method for the calibration of a hydrophone line array in a water-filled tank* — karşılaştırma yönteminin ANSI/ASA S1.20 ve IEC 60565'e dayanan tanımı. https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/12422587

**Uygulama kaynakları**

- `C:\Repos\AcousticMeasurements.Rvs.Methods\Comparison\ComparisonSubstitutionMethod.cs` — hesap (`comparison-substitution@1`)
- `C:\Repos\AcousticMeasurements.Rvs.Methods\Internal\FrequencyGroups.cs` — pulse eleme, gruplama, medyan
- `C:\Repos\AcousticMeasurements.Rvs.Methods\Observations.cs` — `ElectricalLoading` (C.6)
- `C:\Repos\AcousticMeasurements.Recipes\RecipeSuitability.cs` — kararlı bölge ve PW denetimi
- `src\AcousticMeasurements.Measurement.Core\Substitution\` — oturum, hesap ve dışa aktarma katmanı
