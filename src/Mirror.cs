using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace phuse
{
    /// <summary>Hiện màn hình điện thoại trên máy tính bằng scrcpy (thư mục scrcpy cạnh chương trình).</summary>
    class Mirror : IDisposable
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);

        static readonly string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scrcpy", "scrcpy.exe");

        readonly Dictionary<string, Process> windows = new Dictionary<string, Process>();
        volatile bool disposed;

        /// <summary>Gọi (từ luồng nền) khi scrcpy dừng vì lỗi.</summary>
        public event Action<string> Failed;

        public void Open(Device device, bool screenOff)
        {
            Process running;
            if (windows.TryGetValue(device.Serial, out running) && !running.HasExited)
            {
                running.Refresh();
                SetForegroundWindow(running.MainWindowHandle);
                return;
            }
            if (!File.Exists(exe)) throw new IOException("Thiếu scrcpy\\scrcpy.exe cạnh chương trình.");

            // bàn phím uhid: gõ như bàn phím thật, điện thoại tự bỏ dấu tiếng Việt
            string arguments = "--serial=\"" + device.Serial + "\"" +
                " --window-title=\"phuse - " + device.Name.Replace("\"", "") + "\"" +
                " --keyboard=uhid --stay-awake" +
                (screenOff ? " --turn-screen-off" : "");
            var info = new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(exe)
            };
            // dùng chung adb với phuse: hai bản adb khác nhau sẽ tắt server của nhau
            info.EnvironmentVariables["ADB"] = Adb.Path;

            var process = new Process { StartInfo = info, EnableRaisingEvents = true };
            var errors = new StringBuilder();
            DataReceivedEventHandler collect = (s, e) =>
            {
                if (e.Data != null && e.Data.Contains("ERROR")) lock (errors) errors.AppendLine(e.Data);
            };
            process.OutputDataReceived += collect;
            process.ErrorDataReceived += collect;
            process.Exited += (s, e) =>
            {
                process.WaitForExit(); // chờ đọc hết output
                if (disposed || process.ExitCode == 0) return;
                string detail;
                lock (errors) detail = errors.ToString().Trim();
                Log.Write("scrcpy dừng, mã " + process.ExitCode + ": " + detail);
                var handler = Failed;
                if (handler != null) handler(detail.Length > 0 ? detail : "mã lỗi " + process.ExitCode);
            };
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            windows[device.Serial] = process;
            Log.Write("Xem màn hình " + device.Name + " " + device.Serial);
        }

        public void Dispose()
        {
            disposed = true;
            foreach (Process p in windows.Values)
            {
                try
                {
                    if (p.HasExited) continue;
                    p.Refresh();
                    // đóng cửa sổ tử tế để scrcpy bật lại màn hình điện thoại
                    if (!p.CloseMainWindow() || !p.WaitForExit(2000)) p.Kill();
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
            windows.Clear();
        }
    }
}
