- HydroAcoustic Measurement Workbench deki gibi, RVS Tx Vp Hesaplaması, Kalibrasyon Arama Gözlem, Signal Editor sekmelerinin bulunacağı bir .NET48 veya .NET48 e uyumlu netstandart2.0 temelli bir winforms usercontrol hazırlanacaktır(ReferenceCalibrationRvsUserControl)
- ReferenceCalibrationRvsUserControl, _Bilinen projektor(varsayılan)_ metodu ile RVS ölçümleri için gerekli `S#2 kalibrasyon(Calibration Library)` kartında yer alan ölçüm için gerekli kalibrasyon/ölçüm bilgilerini sağlayacaktır
- ReferenceCalibrationRvsUserControl, _Referans hidrofon ile karşılaştırma(yerine koyma)_ metodu ile RVS ölçümleri için gerekli `S#2 kalibrasyon(Calibration Library)` kartında yer alan ölçüm için gerekli kalibrasyon/ölçüm bilgilerini sağlayacaktır
- ReferenceCalibrationRvsUserControl den gelecek kalibrasyon/ölçüm/uyarı/gereklilik/eksiklik bilgileri log a yazılabilecektir.
- ReferenceCalibrationRvsUserControl den gelecek kalibrasyon/ölçüm bilgileri eksiksiz olduğunda, RVS ölçümleri sorunsuzca gerçekleşebilecektir.
- ReferenceCalibrationRvsUserControl, Visual Studio 2022 veya 2026 C# Winforms uygulamaları için, toolbox dan tasarlanan winforms Form üzerine sürükle-bırak ile kullanılacaktır.
- ReferenceCalibrationRvsUserControl ün properties yetenekleri olabildiğince geniş tutulacak, dock, kalibrasyon dosyalarının bulunduğu folderlar... gibi özellikler dışarıdan ayarlanabilecektir.
- ReferenceCalibrationRvsUserControl ve üzerinde yer alan tüm kontroller responsive olacaktır.
- ReferenceCalibrationRvsUserControl üzerinde yer alan tüm kontroller, properties aracılığı ile hide/show yapılabilecektir
  örneğin;
  _ Rvs Tx Vp Hesaplaması sekmesinde yer alan;Calculated Tx Grafiği, hemen altındaki calculated tx verilerini gösteren Data Grid View, hemen altındaki hesaplama izi ve Metin Rapor alanları, GUI ye sürükle bırak ile yerleştirilen ReferenceCalibrationRvsUserControl ün properties ayarlarında, show/hide yapılabilecek alanlara sahip olacaktır.
  _ Kalibrasyon Arama/Gözlem sekmesindeki aşağıdaki görselde verilen alanlar hide/show yapılabilecektir.
  ![Kalibrasyon-arama-gozlem](Kalibrasyon-arama-gozlem.png)
- ReferenceCalibrationRvsUserControl deki tüm değişimler eventler/property ler yardımı ile dış dünyaya açılacaktır.
- ReferenceCalibrationRvsUserControl içerisindeki değişimler/seçimler/veri güncellemeleri/hesaplamalar... kendi içerisinde kullanımı kapsamında da dinamik güncellemeler yapacaktır.
- Kısaca amacım, tüm ölçüm zincirinin(cihazlara bağlantı, kalibrasyon dosyaları, havuz modeli, sinyal modeli, su modeli, rx/tx hesaplama modeli, amplitude estimatori tx sinyal başlangıcının bulunması) üretim seviyesinde bir reçete haline getirilerek, kullanıcının sadece basit/kolay ayarları yaparak RVS/TVR/Yönlülük ölçümlerini yapabileceği bir altyapı kurmak
