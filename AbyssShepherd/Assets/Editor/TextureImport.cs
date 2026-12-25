using UnityEditor;

namespace Abyss.EditorTools
{
    /// <summary>Импорт текстур поверхностей: блочное сжатие, без копии в оперативной памяти.</summary>
    public class TextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Textures/")) return;
            var t = (TextureImporter)assetImporter; bool n = assetPath.Contains("_n.");
            t.textureType = n ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = !n; t.mipmapEnabled = true; t.anisoLevel = 4; t.maxTextureSize = 2048;
            t.textureCompression = TextureImporterCompression.Compressed; t.isReadable = false;
        }
    }
}
