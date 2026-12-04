using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PulseSignalGenerator.Domain.Models;
using PulseSignalGenerator.WinForms.Controls;

namespace AcousticMeasurements.WinForms.SignalEditor.Logic
{
    /// <summary>
    /// PSG <see cref="PulseSweepEditorControl"/>'ün sweep satırlarına erişim. PSG'de dosya diyaloğu olmadan
    /// sweep kaydet/yükle ve "hepsini kaldır" API'si yok. Bu yüzden özel alanlara YANSIMA ile erişilir:
    /// <c>_rows</c> (List&lt;SweepRowEntry&gt;), <c>_commonSampleRate</c>, <c>SyncGridToModel()</c>, <c>RebuildGrid()</c>,
    /// <c>CreateDefaultSegment()</c>.
    /// C:\Repos'ta bu adlar değişirse <see cref="IsSupported"/> false olur ve özellik sessizce devre dışı kalır;
    /// pulse oturumu bundan etkilenmez.
    /// KALICI ÇÖZÜM ÖNERİSİ (Açık İşler): PSG'ye public GetSweeps/SetSweeps(…) ve ClearAll() eklenmesi.
    /// </summary>
    internal static class PsgSweepAccess
    {
        private const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

        private static readonly FieldInfo? RowsField = typeof(PulseSweepEditorControl).GetField("_rows", Priv);
        private static readonly FieldInfo? SampleRateField = typeof(PulseSweepEditorControl).GetField("_commonSampleRate", Priv);
        private static readonly MethodInfo? SyncMethod = typeof(PulseSweepEditorControl).GetMethod("SyncGridToModel", Priv, null, Type.EmptyTypes, null);
        private static readonly MethodInfo? RebuildMethod = typeof(PulseSweepEditorControl).GetMethod("RebuildGrid", Priv, null, Type.EmptyTypes, null);
        private static readonly MethodInfo? DefaultSegmentMethod = typeof(PulseSweepEditorControl).GetMethod("CreateDefaultSegment", Priv, null, Type.EmptyTypes, null);

        private static readonly Type? EntryType =
            RowsField?.FieldType.IsGenericType == true ? RowsField.FieldType.GetGenericArguments()[0] : null;
        private static readonly PropertyInfo? SegmentProp = EntryType?.GetProperty("Segment");
        private static readonly PropertyInfo? GeneratedProp = EntryType?.GetProperty("IsGenerated");
        private static readonly PropertyInfo? DirtyProp = EntryType?.GetProperty("IsDirty");

        /// <summary>Yansıma hedeflerinin hepsi bulundu mu.</summary>
        public static bool IsSupported =>
            RowsField != null && SampleRateField != null && SyncMethod != null && RebuildMethod != null &&
            EntryType != null && SegmentProp != null && GeneratedProp != null && DirtyProp != null;

        /// <summary>Bir sweep satırının kalıcı hâli.</summary>
        public sealed class SweepRow
        {
            public PulseSweepSegment Segment { get; set; } = new PulseSweepSegment();
            public bool IsGenerated { get; set; }
            public bool IsDirty { get; set; }
        }

        /// <summary>Tablodaki satırları (kullanıcının yazmakta olduğu değerler dahil) okur. Desteklenmiyorsa null.</summary>
        public static List<SweepRow>? Read(PulseSweepEditorControl editor, out double sampleRate)
        {
            sampleRate = 0;
            if (!IsSupported) return null;
            try { SyncMethod!.Invoke(editor, null); } catch { /* grid henüz oluşmadıysa model zaten günceldir */ }

            sampleRate = (double)SampleRateField!.GetValue(editor)!;
            var list = (IList)RowsField!.GetValue(editor)!;
            var result = new List<SweepRow>();
            foreach (var entry in list)
            {
                if (!(SegmentProp!.GetValue(entry) is PulseSweepSegment seg)) continue;
                result.Add(new SweepRow
                {
                    Segment = seg,
                    IsGenerated = (bool)GeneratedProp!.GetValue(entry)!,
                    IsDirty = (bool)DirtyProp!.GetValue(entry)!
                });
            }
            return result;
        }

        /// <summary>Satırları tabloya yazar ve tabloyu yeniden kurar. Boş listede tek varsayılan satır bırakır.</summary>
        public static bool Write(PulseSweepEditorControl editor, IReadOnlyList<SweepRow> rows, double sampleRate)
        {
            if (!IsSupported) return false;
            var list = (IList)RowsField!.GetValue(editor)!;
            list.Clear();
            foreach (var r in rows)
            {
                var entry = Activator.CreateInstance(EntryType!, nonPublic: true)!;
                SegmentProp!.SetValue(entry, r.Segment);
                GeneratedProp!.SetValue(entry, r.IsGenerated);
                DirtyProp!.SetValue(entry, r.IsDirty);
                list.Add(entry);
            }
            if (list.Count == 0)
            {
                var entry = Activator.CreateInstance(EntryType!, nonPublic: true)!;
                SegmentProp!.SetValue(entry, DefaultSegment(editor));
                list.Add(entry);
            }
            if (sampleRate > 0 && !double.IsNaN(sampleRate) && !double.IsInfinity(sampleRate))
                SampleRateField!.SetValue(editor, sampleRate);
            RebuildMethod!.Invoke(editor, null);
            return true;
        }

        /// <summary>
        /// Tüm sweep satırlarını ve pulse gruplarını kaldırır. Sweep tablosunda tek varsayılan satır kalır.
        /// Yansıma desteklenmese de pulse'lar kaldırılır.
        /// </summary>
        public static int ClearAll(PulseSweepEditorControl sweep, PulseSegmentEditorControl pulse)
        {
            int removed = pulse.Segments.Count;
            foreach (var id in pulse.Segments.Select(s => s.SourceSweepId).Distinct().ToList())
                pulse.RemovePulseGroup(id);
            if (IsSupported) Write(sweep, Array.Empty<SweepRow>(), 0);
            return removed;
        }

        private static PulseSweepSegment DefaultSegment(PulseSweepEditorControl editor)
        {
            try
            {
                if (DefaultSegmentMethod?.Invoke(editor, null) is PulseSweepSegment s) return s;
            }
            catch { }
            return new PulseSweepSegment();
        }
    }
}
