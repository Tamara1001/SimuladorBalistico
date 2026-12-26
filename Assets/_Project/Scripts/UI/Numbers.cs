using System.Globalization;

namespace BallisticSimulator.UI
{
    /// <summary>
    /// Números como se escriben en español, iguales en el editor y en la web
    /// (donde el idioma del sistema no está disponible).
    /// </summary>
    public static class Numbers
    {
        private static readonly NumberFormatInfo Spanish = new NumberFormatInfo
        {
            NumberDecimalSeparator = ",",
            NumberGroupSeparator   = " ",
        };

        public static string Of(float value, string format = "0.0") => value.ToString(format, Spanish);

        /// <summary>Acepta coma o punto como separador decimal.</summary>
        public static bool TryParse(string text, out float value) =>
            float.TryParse(text.Replace(" ", "").Replace(',', '.'),
                NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !float.IsInfinity(value) && !float.IsNaN(value);
    }
}
