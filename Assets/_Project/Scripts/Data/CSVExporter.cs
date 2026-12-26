using System;
using System.IO;
using System.Text;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace BallisticSimulator.Data
{
    /// <summary>
    /// Exporta una sesión completa a CSV. En escritorio lo guarda en
    /// Application.persistentDataPath/Sessions/ y abre la carpeta; en web lo descarga el navegador.
    /// </summary>
    public static class CSVExporter
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void DownloadTextFile(string fileName, string content);
#endif

        /// <summary>
        /// Exporta la sesión. Devuelve el nombre del archivo, o null si no hay disparos.
        /// </summary>
        public static string Export(SessionData session)
        {
            if (session == null || session.Shots.Count == 0) return null;

            session.Close();
            string fileName = $"Session_{session.SessionId}_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            string content  = BuildCsv(session);

#if UNITY_WEBGL && !UNITY_EDITOR
            DownloadTextFile(fileName, content);
#else
            string folder = Path.Combine(Application.persistentDataPath, "Sessions");
            Directory.CreateDirectory(folder);

            // UTF-8 con BOM: Excel lo necesita para mostrar tildes y ñ correctamente.
            File.WriteAllText(Path.Combine(folder, fileName), content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            OpenFolder(folder);
#endif
            return fileName;
        }

        /// <summary>Arma el contenido del CSV, con una fila por disparo.</summary>
        public static string BuildCsv(SessionData session)
        {
            var sb = new StringBuilder();
            // "sep=;" le indica a Excel qué separador usar, sin importar el idioma del sistema.
            sb.AppendLine("sep=;");
            sb.AppendLine(ShotData.CsvHeader);
            foreach (var shot in session.Shots)
                sb.AppendLine(shot.ToCsvRow());
            return sb.ToString();
        }

        private static void OpenFolder(string folder)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            System.Diagnostics.Process.Start("explorer.exe", folder.Replace("/", "\\"));
#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            System.Diagnostics.Process.Start("open", folder);
#endif
        }
    }
}
