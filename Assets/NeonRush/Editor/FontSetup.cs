using UnityEditor;

namespace NeonRush.EditorTools
{
    /// <summary>Настройки шрифта при импорте: чего нет в Russo One (♪ ▲ ▼ −, эмодзи в названиях песен), берётся из шрифтов Windows.</summary>
    public class FontSetup : AssetPostprocessor
    {
        void OnPreprocessAsset()
        {
            if (!assetPath.Contains("/NeonRush/Resources/Fonts/") || !(assetImporter is TrueTypeFontImporter f)) return;
            f.fontTextureCase = FontTextureCase.Dynamic;
            f.includeFontData = true;
            f.fontNames = new[] { "Russo One", "Arial", "Segoe UI Symbol", "Segoe UI Emoji" };
        }
    }
}
