using System;
using System.Collections.Generic;
using System.Linq;
using AcousticMeasurements.Recipes;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>
    /// Seçili analiz yöntemi: reçete ya da varsayılan (matched-filter). C:\Repos <c>RecipeRunSupport.Resolve</c> ile aynı kural:
    /// anahtar seçilmiş ama kütüphanede yoksa / okunamıyorsa <see cref="Error"/> dolar — ölçüm BAŞLATILMAMALI
    /// (kullanıcı bir yöntem seçmiş; sessizce varsayılana düşmek yanlış yöntem damgası üretir).
    /// </summary>
    public sealed class RecipeChoice
    {
        public const string DefaultDisplayText = "Varsayılan (matched-filter)";

        /// <summary>Seçilen anahtar ("Id@Sürüm"); boş / "default/matched-filter" = varsayılan.</summary>
        public string Key { get; init; } = RecipeCatalog.DefaultKey;
        public MeasurementRecipe? Recipe { get; init; }
        public RecipeCatalogEntry? Entry { get; init; }
        public string? Error { get; init; }
        public string Folder { get; init; } = RecipeCatalog.DefaultFolder;

        public bool IsDefault => Recipe == null && Error == null;

        /// <summary>Yöntem damgası: "Id@Sürüm" ya da "default/matched-filter".</summary>
        public string MethodKey => Recipe?.Key ?? RecipeCatalog.DefaultKey;

        public string DisplayText => Error != null
            ? $"'{Key}' BULUNAMADI"
            : Recipe == null ? DefaultDisplayText : $"{Recipe.Name} v{Recipe.Version}  [{Recipe.Key}]";

        public static RecipeChoice Default { get; } = new RecipeChoice();

        /// <summary>Anahtarı kütüphaneden çözer (klasör boş = C:\Repos varsayılanı %AppData%\AcousticMeasurements\Recipes).</summary>
        public static RecipeChoice Resolve(string? key, string? folder)
        {
            string dir = string.IsNullOrWhiteSpace(folder) ? RecipeCatalog.DefaultFolder : folder!.Trim();
            if (string.IsNullOrWhiteSpace(key) || RecipeCatalog.IsDefaultKey(key)) return new RecipeChoice { Folder = dir };
            try
            {
                var entry = new RecipeCatalog(dir).Find(key!.Trim());
                if (entry == null)
                    return new RecipeChoice { Key = key!, Folder = dir, Error = $"seçili reçete '{key}' kütüphanede yok ({dir})." };
                if (!entry.IsValid || entry.Recipe == null)
                    return new RecipeChoice { Key = key!, Folder = dir, Entry = entry, Error = $"reçete '{key}' okunamadı: {entry.Error}" };
                return new RecipeChoice { Key = entry.Key, Folder = dir, Entry = entry, Recipe = entry.Recipe };
            }
            catch (Exception ex)
            {
                return new RecipeChoice { Key = key!, Folder = dir, Error = $"reçete '{key}' yüklenemedi: {ex.Message}" };
            }
        }

        /// <summary>Kütüphanedeki reçeteler (geçersizler de — seçicide uyarıyla gösterilir).</summary>
        public static IReadOnlyList<RecipeCatalogEntry> List(string? folder)
        {
            try
            {
                string dir = string.IsNullOrWhiteSpace(folder) ? RecipeCatalog.DefaultFolder : folder!.Trim();
                return new RecipeCatalog(dir).List().OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            }
            catch { return Array.Empty<RecipeCatalogEntry>(); }
        }
    }
}
