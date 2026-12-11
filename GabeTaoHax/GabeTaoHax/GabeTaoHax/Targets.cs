using System;
using System.Collections.Generic;
using System.IO;

namespace GabeTaoHax
{
    internal static class Targets
    {
        public static string FilePath = "targets.json";
        private static readonly HashSet<string> Names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _dirty;

        public static int Count { get { return Names.Count; } }

        public static void Load(string path)
        {
            FilePath = path;
            try
            {
                if (!File.Exists(path)) return;
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (trimmed.Length > 0) Names.Add(trimmed);
                }
                Log.Line("targets loaded: " + Names.Count);
            }
            catch (Exception ex) { Log.Line("targets load: " + ex.Message); }
        }

        public static void Add(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (!Names.Add(name)) return;
            _dirty = true;
        }

        public static void Save()
        {
            if (!_dirty) return;
            _dirty = false;
            try { File.WriteAllLines(FilePath, new List<string>(Names)); } catch { }
        }
    }
}