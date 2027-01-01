using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KaiCleave
{
    internal static class ConfigFile
    {
        private static string Key(string raw)
        {
            string line = raw.TrimStart();
            int eq = line.IndexOf('=');
            if (eq <= 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') return null;
            return line.Substring(0, eq).Trim();
        }

        internal static Dictionary<string, string> Parse(IEnumerable<string> lines)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in lines)
            {
                string key = Key(line);
                if (key != null) result[key] = line.Substring(line.IndexOf('=') + 1).Trim();
            }
            return result;
        }

        internal static void Save(string path, string defaults)
        {
            // Keep comments and extensions in existing files. Update duplicate known keys
            // consistently because the loader reads the last occurrence.
            string output = defaults;
            if (File.Exists(path))
            {
                var wanted = Parse(defaults.Split('\n'));
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var text = new StringBuilder();
                foreach (string raw in File.ReadAllLines(path, new UTF8Encoding(false, true)))
                {
                    string key = Key(raw);
                    if (key != null && wanted.TryGetValue(key, out string value))
                    {
                        text.AppendLine(raw.Substring(0, raw.IndexOf('=') + 1) + value);
                        seen.Add(key);
                    }
                    else text.AppendLine(raw);
                }
                foreach (var kv in wanted)
                    if (!seen.Contains(kv.Key)) text.AppendLine(kv.Key + "=" + kv.Value);
                output = text.ToString();
            }

            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, output, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }

    internal static class Lang
    {
        private static bool _ru;
        internal static void Load(string root)
        {
            string path = Path.Combine(root, "LANGUAGE.current.txt");
            _ru = File.Exists(path) && string.Equals(File.ReadAllText(path).Trim(), "RU",
                StringComparison.OrdinalIgnoreCase);
        }
        internal static string Pick(string ru, string en) => _ru ? ru : en;
    }
}
