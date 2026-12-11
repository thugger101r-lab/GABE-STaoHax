using System;
using System.IO;

namespace GabeTaoHax
{
    internal static class Log
    {
        private const long MaxBytes = 4L * 1024L * 1024L;

        public static string FilePath = "gabetoahax.log";
        private static readonly object Sync = new object();
        private static bool _ready;

        private static void Ensure()
        {
            if (_ready) return;
            try { File.WriteAllText(FilePath, "=== GabeTaoHax " + DateTime.Now.ToString("u") + " ===\r\n"); }
            catch { }
            _ready = true;
        }

        public static void Line(string message)
        {
            lock (Sync)
            {
                Ensure();
                try
                {
                    FileInfo info = new FileInfo(FilePath);
                    if (info.Exists && info.Length > MaxBytes)
                        File.WriteAllText(FilePath, "=== GabeTaoHax rotated " + DateTime.Now.ToString("u") + " ===\r\n");

                    File.AppendAllText(FilePath, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + message + "\r\n");
                }
                catch { }
            }
        }

        public static void Write(string message) { Line(message); }
    }
}