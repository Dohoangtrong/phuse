using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PhoneMouse
{
    /// <summary>Một dòng trong danh sách điện thoại.</summary>
    class Device
    {
        public string Serial;   // serial USB hoặc ip:port
        public string Name;
        public string State;    // device | unauthorized | offline | found
        public bool Wireless;

        public bool Ready { get { return State == "device"; } }
    }

    static class Adb
    {
        public static readonly string Path = Find();

        static string Find()
        {
            var candidates = new List<string>();
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            candidates.Add(System.IO.Path.Combine(baseDir, "adb.exe"));
            candidates.Add(System.IO.Path.Combine(baseDir, "platform-tools", "adb.exe"));
            foreach (string env in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" })
            {
                string root = Environment.GetEnvironmentVariable(env);
                if (!string.IsNullOrEmpty(root))
                    candidates.Add(System.IO.Path.Combine(root, "platform-tools", "adb.exe"));
            }
            candidates.Add(System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Android\Sdk\platform-tools\adb.exe"));

            foreach (string c in candidates)
                if (File.Exists(c)) return c;
            return "adb"; // trông chờ vào PATH
        }

        public static ProcessStartInfo StartInfo(string arguments)
        {
            return new ProcessStartInfo(Path, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
        }

        /// <summary>Chạy một lệnh adb và trả về stdout + stderr.</summary>
        public static string Run(string arguments, int timeoutMs = 15000)
        {
            var output = new StringBuilder();
            using (var p = new Process { StartInfo = StartInfo(arguments) })
            {
                DataReceivedEventHandler collect = (s, e) =>
                {
                    if (e.Data != null) lock (output) output.AppendLine(e.Data);
                };
                p.OutputDataReceived += collect;
                p.ErrorDataReceived += collect;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.StandardInput.Close();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch (InvalidOperationException) { }
                    return "Hết thời gian chờ: adb " + arguments;
                }
                p.WaitForExit(500);
            }
            lock (output) return output.ToString().Trim();
        }

        /// <summary>Thiết bị adb đang thấy, cộng với điện thoại bật Gỡ lỗi không dây trong mạng LAN.</summary>
        public static List<Device> ListDevices()
        {
            var list = ParseDevices(Run("devices -l"));
            foreach (Device found in ParseMdns(Run("mdns services", 5000)))
            {
                string host = found.Serial.Split(':')[0];
                // đã kết nối rồi (theo ip hoặc theo tên mDNS) thì không liệt kê lại
                bool known = list.Exists(d => d.Serial.StartsWith(host + ":") || d.Serial.StartsWith(found.Name + "."));
                if (!known) list.Add(found);
            }
            return list;
        }

        public static List<Device> ParseDevices(string text)
        {
            var list = new List<Device>();
            foreach (string line in text.Split('\n'))
            {
                var m = Regex.Match(line.Trim(), @"^(\S+(?: \(\d+\))?(?:\._adb[\w-]*\._tcp\.?)?)\s+(device|unauthorized|offline|authorizing|connecting)\b(.*)$");
                if (!m.Success) continue;
                string serial = m.Groups[1].Value;
                var model = Regex.Match(m.Groups[3].Value, @"model:(\S+)");
                list.Add(new Device
                {
                    Serial = serial,
                    State = m.Groups[2].Value,
                    Name = model.Success ? model.Groups[1].Value.Replace('_', ' ') : "Android",
                    Wireless = serial.Contains(":") || serial.Contains("._adb")
                });
            }
            return list;
        }

        public static List<Device> ParseMdns(string text)
        {
            var list = new List<Device>();
            foreach (string line in text.Split('\n'))
            {
                var m = Regex.Match(line.Trim(), @"^(.+?)\s+(_adb(?:-tls-connect)?\._tcp)\.?\s+(\d+\.\d+\.\d+\.\d+:\d+)$");
                if (!m.Success) continue;
                list.Add(new Device
                {
                    Serial = m.Groups[3].Value,
                    Name = m.Groups[1].Value.Trim(),
                    State = "found",
                    Wireless = true
                });
            }
            return list;
        }
    }
}
