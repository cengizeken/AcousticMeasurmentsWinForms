namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui
{
    /// <summary>Kontrolün kullandığı klasörlerden biri.</summary>
    public enum ReferenceSetFolderKind
    {
        /// <summary>Ölçüm koşuları (RunRoot): …_DAQ-RVS_RS-K1, …_DIG-RVS_HUT-K1, tek ölçümler.</summary>
        Runs,
        /// <summary>Referans Setleri (reference-set.json).</summary>
        ReferenceSets,
        /// <summary>HUT serileri (hut-series.json, konum başına kalibrasyon dosyaları).</summary>
        HutSeries
    }

    /// <summary>Kullanılan klasörler (boş ayarlar çözülmüş hâliyle).</summary>
    public sealed class ReferenceSetFolders
    {
        public ReferenceSetFolders(string runs, string referenceSets, string hutSeries,
                                   bool runsIsDefault, bool referenceSetsIsDefault, bool hutSeriesIsDefault, bool hasUserChoice)
        {
            Runs = runs; ReferenceSets = referenceSets; HutSeries = hutSeries;
            RunsIsDefault = runsIsDefault; ReferenceSetsIsDefault = referenceSetsIsDefault; HutSeriesIsDefault = hutSeriesIsDefault;
            HasUserChoice = hasUserChoice;
        }

        public string Runs { get; }
        public string ReferenceSets { get; }
        public string HutSeries { get; }
        public bool RunsIsDefault { get; }
        public bool ReferenceSetsIsDefault { get; }
        public bool HutSeriesIsDefault { get; }
        /// <summary>Kullanıcı ekrandan en az bir klasör seçti (tasarımcı değerinin önünde).</summary>
        public bool HasUserChoice { get; }

        public string Get(ReferenceSetFolderKind k) => k == ReferenceSetFolderKind.Runs ? Runs : k == ReferenceSetFolderKind.ReferenceSets ? ReferenceSets : HutSeries;
        public bool IsDefault(ReferenceSetFolderKind k) => k == ReferenceSetFolderKind.Runs ? RunsIsDefault : k == ReferenceSetFolderKind.ReferenceSets ? ReferenceSetsIsDefault : HutSeriesIsDefault;
    }
}
