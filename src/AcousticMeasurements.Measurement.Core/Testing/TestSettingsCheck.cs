using System;
using System.Collections.Generic;
using System.Linq;

namespace AcousticMeasurements.Measurement.Testing
{
    public enum TestIssueLevel { Info, Warning, Missing, Error }

    /// <summary>Test Ayarları denetim kalemi (hazır olma listesine çevrilir).</summary>
    public sealed class TestIssue
    {
        public TestIssue(string code, TestIssueLevel level, string title, string message)
        {
            Code = code; Level = level; Title = title; Message = message;
        }

        public string Code { get; }
        public TestIssueLevel Level { get; }
        public string Title { get; }
        public string Message { get; }
        public override string ToString() => $"[{Level}] {Title}: {Message}";
    }

    /// <summary>Ölçüm başlamadan önce Test Ayarları denetimi (UI'sız).</summary>
    public static class TestSettingsCheck
    {
        /// <param name="quantity">Şimdiki ölçüm: "TVR" ya da "RVS".</param>
        /// <param name="planFrequenciesHz">Signal Editor pulse frekansları.</param>
        /// <param name="isSubstitution">Yerine koyma: kriter sonuca (M_test) uygulanır, referans koşusunda seri no gerekmez.</param>
        /// <param name="isReferenceStep">Yerine koymada referans koşusu mu.</param>
        /// <param name="requireSerialNo">Seri no zorunlu mu.</param>
        /// <param name="blockExpiredDevices">Süresi geçmiş cihaz Hata mı (true) Uyarı mı.</param>
        public static List<TestIssue> Check(TestSnapshot test, string quantity, IEnumerable<double> planFrequenciesHz,
                                            bool isSubstitution = false, bool isReferenceStep = false,
                                            bool requireSerialNo = true, bool blockExpiredDevices = false)
        {
            var list = new List<TestIssue>();
            if (test == null) return list;
            var freqs = (planFrequenciesHz ?? Enumerable.Empty<double>()).Where(f => f > 0).Distinct().OrderBy(f => f).ToList();
            var at = test.TakenAt;

            // Ürün
            if (test.Product != null)
            {
                list.Add(new TestIssue("TEST_PRODUCT", TestIssueLevel.Info, "Ürün", test.Product.DisplayName));
                if (!string.Equals(test.Product.Measurement, quantity, StringComparison.OrdinalIgnoreCase))
                    list.Add(new TestIssue("TEST_PRODUCT_KIND", TestIssueLevel.Warning, "Ürün",
                        $"Ürün şablonu {test.Product.Measurement} ölçümü için; şimdiki ölçüm {quantity}. Şablonu yeniden uygulayın ya da ölçüm türünü değiştirin."));
            }

            // Seri no (yerine koymanın referans koşusunda ölçülen ürün yok)
            bool needSerial = requireSerialNo && !(isSubstitution && isReferenceStep);
            if (needSerial && string.IsNullOrWhiteSpace(test.Info.SerialNo))
                list.Add(new TestIssue("TEST_SERIAL", TestIssueLevel.Missing, "Ölçüm Bilgileri", "Seri No boş."));
            else if (!string.IsNullOrWhiteSpace(test.Info.SerialNo))
                list.Add(new TestIssue("TEST_INFO", TestIssueLevel.Info, "Ölçüm Bilgileri",
                    $"Seri No {test.Info.SerialNo}" + (string.IsNullOrWhiteSpace(test.Info.OperatorName) ? "" : " · " + test.Info.OperatorName)));

            // Cihazlar
            // Kalibrasyon dosyasından gelen cihazların geçerliliği Kalibrasyon kalemlerinde (CAL_*) zaten denetlenir; burada yalnız elle girilenler.
            var used = test.Devices.Where(d => d.Used).ToList();
            var manual = used.Where(d => d.Source == TestDeviceSource.Manual).ToList();
            foreach (var d in manual.Where(d => d.IsCalibrationValid(at) == false))
                list.Add(new TestIssue("TEST_DEVICE_EXPIRED", blockExpiredDevices ? TestIssueLevel.Error : TestIssueLevel.Warning, "Kullanılan Cihazlar",
                    $"{d}: kalibrasyon süresi geçmiş ({d.CalibrationDueDate:dd.MM.yyyy})."));
            foreach (var d in manual.Where(d => d.IsCalibrationValid(at) == true && (d.CalibrationDueDate!.Value.Date - at.Date).TotalDays <= 30))
                list.Add(new TestIssue("TEST_DEVICE_DUE_SOON", TestIssueLevel.Info, "Kullanılan Cihazlar",
                    $"{d}: kalibrasyon {d.CalibrationDueDate:dd.MM.yyyy}'de bitiyor."));
            if (used.Count == 0)
                list.Add(new TestIssue("TEST_DEVICES", TestIssueLevel.Info, "Kullanılan Cihazlar", "Rapora girecek cihaz yok."));

            // Kriterler
            var c = test.Criteria;
            if (c == null)
            {
                list.Add(new TestIssue("TEST_CRITERIA_NONE", TestIssueLevel.Info, "Geçti/Kaldı Kriterleri",
                    "Kriter yüklü değil — sonuç DEĞERLENDİRİLMEDİ olur."));
                return list;
            }
            var rules = c.RulesFor(quantity).ToList();
            list.Add(new TestIssue("TEST_CRITERIA", TestIssueLevel.Info, "Geçti/Kaldı Kriterleri",
                c + (isSubstitution ? " · yerine koymada sonuca (M_test) uygulanır" : "")));
            if (rules.Count == 0)
            {
                list.Add(new TestIssue("TEST_CRITERIA_KIND", TestIssueLevel.Warning, "Geçti/Kaldı Kriterleri",
                    $"Kriter setinde {quantity} kuralı yok — bu ölçüm değerlendirilmez."));
                return list;
            }
            var unlimited = freqs.Where(f => c.LimitsAt(quantity, f).RuleIds.Count == 0).ToList();
            if (unlimited.Count > 0)
                list.Add(new TestIssue("TEST_CRITERIA_RANGE", TestIssueLevel.Info, "Geçti/Kaldı Kriterleri",
                    $"{unlimited.Count} frekansta sınır yok (yalnız bilgi): {Join(unlimited)}."));
            var missing = (c.RequiredFrequenciesHz ?? new List<double>()).Where(r => !freqs.Any(f => LimitCriteria.SameFrequency(f, r))).ToList();
            if (missing.Count > 0)
                list.Add(new TestIssue("TEST_CRITERIA_FREQ", TestIssueLevel.Warning, "Geçti/Kaldı Kriterleri",
                    $"Zorunlu {missing.Count} frekans sinyal planında yok — sonuç EKSİK olur: {Join(missing)}."));
            foreach (var r in rules.Where(r => r.Required))
            {
                var (lo, hi) = r.Range;
                if (!freqs.Any(f => r.TryLimitsAt(f, out _, out _)))
                    list.Add(new TestIssue("TEST_CRITERIA_RULE", TestIssueLevel.Warning, "Geçti/Kaldı Kriterleri",
                        $"Zorunlu kural {r.Id} ({TestFormat.Khz(lo)}–{TestFormat.Khz(hi)} kHz) planın hiçbir frekansına uymuyor — sonuç EKSİK olur."));
            }
            return list;
        }

        private static string Join(List<double> f) =>
            string.Join(", ", f.Take(6).Select(x => TestFormat.Khz(x) + " kHz")) + (f.Count > 6 ? " …" : "");
    }
}
