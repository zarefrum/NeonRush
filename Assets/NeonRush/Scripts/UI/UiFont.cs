using UnityEngine;

namespace NeonRush
{
    /// <summary>Шрифт всех надписей игры: Russo One (свободная лицензия OFL, файл рядом со шрифтом).</summary>
    public static class UiFont
    {
        static Font _font;

        public static Font Get
        {
            get
            {
                if (_font == null) _font = Resources.Load<Font>("Fonts/RussoOne-Regular");
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        /// <summary>Заголовки и цифры: наклон без «жирного» — Russo One уже плотный, двойная жирность его замыливает.</summary>
        public const FontStyle Strong = FontStyle.Italic;
    }
}
