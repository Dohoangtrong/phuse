using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace phuse
{
    /// <summary>Cài đặt lưu trong phuse.ini cạnh chương trình, mỗi dòng "khoá=giá trị".</summary>
    static class Settings
    {
        static readonly string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "phuse.ini");
        static readonly Dictionary<string, string> values = Load();

        static Dictionary<string, string> Load()
        {
            var result = new Dictionary<string, string>();
            try
            {
                if (File.Exists(path))
                    foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        int at = line.IndexOf('=');
                        if (at > 0) result[line.Substring(0, at)] = line.Substring(at + 1);
                    }
            }
            catch (IOException ex) { Log.Write("Không đọc được cài đặt: " + ex.Message); }
            catch (UnauthorizedAccessException ex) { Log.Write("Không đọc được cài đặt: " + ex.Message); }
            return result;
        }

        public static string Get(string key, string fallback)
        {
            string value;
            return values.TryGetValue(key, out value) ? value : fallback;
        }

        public static int GetInt(string key, int fallback, int min, int max)
        {
            int value;
            return int.TryParse(Get(key, ""), out value) && value >= min && value <= max ? value : fallback;
        }

        public static bool GetBool(string key, bool fallback)
        {
            bool value;
            return bool.TryParse(Get(key, ""), out value) ? value : fallback;
        }

        public static void Set(string key, object value)
        {
            string text = Convert.ToString(value);
            if (Get(key, null) == text) return;
            values[key] = text;
            try
            {
                var lines = new List<string>();
                foreach (var pair in values) lines.Add(pair.Key + "=" + pair.Value);
                File.WriteAllLines(path, lines, Encoding.UTF8);
            }
            catch (IOException ex) { Log.Write("Không lưu được cài đặt: " + ex.Message); }
            catch (UnauthorizedAccessException ex) { Log.Write("Không lưu được cài đặt: " + ex.Message); }
        }
    }
}
