using UnityEditor;

namespace Labs.EditorTools
{
    /// <summary>Настройки импорта шрифтов: динамический атлас, встроенные данные шрифта и запасные системные шрифты для символов (стрелки, ✓, ▶).</summary>
    public class FontImport : AssetPostprocessor
    {
        void OnPreprocessAsset()
        {
            if (!assetPath.StartsWith("Assets/Fonts/") || !(assetImporter is TrueTypeFontImporter ti)) return;
            ti.fontTextureCase = FontTextureCase.Dynamic;
            ti.includeFontData = true;
            ti.fontRenderingMode = FontRenderingMode.Smooth;
            ti.fontNames = new[] { "Segoe UI Symbol", "Segoe UI", "Arial" };
        }
    }
}
