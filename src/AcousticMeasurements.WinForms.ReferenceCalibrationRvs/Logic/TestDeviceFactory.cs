using System;
using System.Collections.Generic;
using System.Linq;
using AcousticMeasurements.Calibration.Catalog.FileNaming;
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.Testing;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>Seçili kalibrasyon dosyalarından "Kullanılan Cihazlar" satırları (ad / MS-PE / SN / tarihler dosya adından).</summary>
    public static class TestDeviceFactory
    {
        /// <summary>Ölçüme giren roller: TVR → RX Referans Hidrofon; RVS bilinen projektör → TX Projektör; yerine koyma → RVS Karşılaştırma Referansı; hepsinde PA ve Filtre / Ön Amfi.</summary>
        public static IReadOnlyList<CalibrationRole> RelevantRoles(AcousticMeasurementKind kind, RvsCalibrationMethod method)
        {
            var roles = new List<CalibrationRole>();
            if (kind == AcousticMeasurementKind.Tvr) roles.Add(CalibrationRole.Hydrophone);
            else if (method == RvsCalibrationMethod.ReferenceSubstitution) roles.Add(CalibrationRole.ReferenceHydrophone);
            else roles.Add(CalibrationRole.Projector);
            roles.Add(CalibrationRole.PowerAmplifier);
            roles.Add(CalibrationRole.FilterPreAmplifier);
            return roles;
        }

        public static List<TestDevice> FromCalibration(IEnumerable<ActiveCalibrationInfo> active, IEnumerable<CalibrationRole>? roles = null)
        {
            var wanted = roles == null ? null : new HashSet<CalibrationRole>(roles);
            var list = new List<TestDevice>();
            foreach (var a in active ?? Enumerable.Empty<ActiveCalibrationInfo>())
            {
                if (wanted != null && !wanted.Contains(a.Role)) continue;
                if (string.IsNullOrWhiteSpace(a.FileName)) continue;
                var d = new TestDevice
                {
                    Source = TestDeviceSource.Calibration,
                    Role = CalibrationRoleInfo.Header(a.Role),
                    CalibrationFile = a.FileName,
                    Name = CalibrationRoleInfo.Header(a.Role),
                    SerialNo = a.SerialNumber ?? ""
                };
                try
                {
                    var n = CalibrationFileName.Parse(a.FileName);
                    if (n.ParseError == null)
                    {
                        d.TypeNo = n.ShortName ?? "";
                        d.MsNo = string.IsNullOrWhiteSpace(n.MsPeNumber) ? "" : "MS-PE-" + n.MsPeNumber;
                        if (!string.IsNullOrWhiteSpace(n.SerialNumber)) d.SerialNo = n.SerialNumber!;
                        d.CalibrationDate = n.CalibrationDate;
                        d.CalibrationDueDate = n.DueDate;
                    }
                    else d.Note = "dosya adından tarih okunamadı";
                }
                catch (Exception ex) { d.Note = ex.Message; }
                list.Add(d);
            }
            return list;
        }
    }
}
