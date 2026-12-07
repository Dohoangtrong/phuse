using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace PhoneMouse
{
    /// <summary>
    /// Kết nối tới một điện thoại: đẩy server lên máy, mở "adb shell" và ghi HID report vào stdin.
    /// Việc ghi nằm ở luồng riêng để hook chuột của Windows không bao giờ bị chặn.
    /// </summary>
    class PhoneLink : IDisposable
    {
        const string RemoteJar = "/data/local/tmp/phonemouse.jar";

        readonly Queue<byte[]> queue = new Queue<byte[]>();
        readonly object gate = new object();
        Process process;
        volatile bool closed;
        readonly System.Text.StringBuilder errors = new System.Text.StringBuilder();

        public bool IsClosed { get { return closed; } }
        /// <summary>Lý do đứt kết nối, để hiện lên và ghi nhật ký.</summary>
        public string LostReason = "";

        public readonly Device Device;
        public readonly bool Keyboard;
        /// <summary>Kích thước màn hình theo hướng hiện tại.</summary>
        public Size Screen = new Size(1080, 2400);

        /// <summary>Gọi (từ luồng nền) khi kết nối bị đứt ngoài ý muốn.</summary>
        public event Action<PhoneLink> Lost;

        PhoneLink(Device device, bool keyboard)
        {
            Device = device;
            Keyboard = keyboard;
        }

        public static PhoneLink Connect(Device device, bool keyboard)
        {
            string jar = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mouse-server.jar");
            if (!File.Exists(jar)) throw new IOException("Thiếu file mouse-server.jar cạnh chương trình.");

            string target = "-s \"" + device.Serial + "\" ";
            string push = Adb.Run(target + "push \"" + jar + "\" " + RemoteJar, 30000);
            if (!push.Contains("pushed")) throw new IOException("Không chép được file lên điện thoại:\n" + push);

            var link = new PhoneLink(device, keyboard);
            try
            {
                link.Start(target);
            }
            catch
            {
                link.Dispose();
                throw;
            }
            link.RefreshScreen();
            return link;
        }

        void Start(string target)
        {
            process = new Process
            {
                StartInfo = Adb.StartInfo(target + "shell -T \"CLASSPATH=" + RemoteJar +
                    " app_process / MouseServer" + (Keyboard ? " keyboard" : "") + "\"")
            };

            var ready = new ManualResetEvent(false);
            string status = null;

            process.OutputDataReceived += (s, e) =>
            {
                if (e.Data == null || status == null)
                {
                    if (e.Data != null && e.Data != "READY" && !e.Data.StartsWith("ERROR"))
                    {
                        lock (errors) errors.AppendLine(e.Data);
                        return;
                    }
                    status = e.Data ?? "EOF";
                    ready.Set();
                }
                if (e.Data == null) Fail("phiên adb shell đã kết thúc");
            };
            process.ErrorDataReceived += (s, e) =>
            {
                if (e.Data != null) lock (errors) errors.AppendLine(e.Data);
            };
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (!ready.WaitOne(10000) || status != "READY")
            {
                Thread.Sleep(200); // chờ nốt stderr
                closed = true;
                string detail;
                lock (errors) detail = errors.ToString().Trim();
                throw new IOException("Điện thoại không khởi động được chuột ảo (cần Android 9 trở lên).\n" +
                    status + "\n" + detail);
            }

            new Thread(WriteLoop) { IsBackground = true, Name = "phone-writer" }.Start();
        }

        public void RefreshScreen()
        {
            string text = Adb.Run("-s \"" + Device.Serial + "\" shell dumpsys window displays", 5000);
            var m = Regex.Match(text, @"\bcur=(\d+)x(\d+)");
            if (m.Success) Screen = new Size(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
        }

        public void SendMouse(int buttons, int dx, int dy, int wheel, int pan)
        {
            dx = Math.Max(-32767, Math.Min(32767, dx));
            dy = Math.Max(-32767, Math.Min(32767, dy));
            Enqueue(new byte[]
            {
                1, (byte)buttons,
                (byte)dx, (byte)(dx >> 8),
                (byte)dy, (byte)(dy >> 8),
                (byte)(sbyte)Math.Max(-127, Math.Min(127, wheel)),
                (byte)(sbyte)Math.Max(-127, Math.Min(127, pan))
            });
        }

        public void SendKeyboard(byte modifiers, IList<byte> keys)
        {
            if (!Keyboard) return;
            var packet = new byte[9];
            packet[0] = 2;
            packet[1] = modifiers;
            for (int i = 0; i < 6 && i < keys.Count; i++) packet[3 + i] = keys[i];
            Enqueue(packet);
        }

        void Enqueue(byte[] packet)
        {
            lock (gate)
            {
                if (closed) return;
                queue.Enqueue(packet);
                Monitor.Pulse(gate);
            }
        }

        void WriteLoop()
        {
            try
            {
                Stream stdin = process.StandardInput.BaseStream;
                while (true)
                {
                    byte[] packet;
                    lock (gate)
                    {
                        while (queue.Count == 0 && !closed) Monitor.Wait(gate);
                        if (queue.Count == 0) break; // đã đóng và gửi hết
                        packet = queue.Dequeue();
                    }
                    stdin.Write(packet, 0, packet.Length);
                    stdin.Flush();
                }
                stdin.Close(); // server thấy EOF và tự thoát
            }
            catch (IOException ex) { Fail("lỗi gửi dữ liệu: " + ex.Message); }
            catch (ObjectDisposedException ex) { Fail("lỗi gửi dữ liệu: " + ex.Message); }
            catch (InvalidOperationException ex) { Fail("lỗi gửi dữ liệu: " + ex.Message); }
        }

        void Fail(string cause)
        {
            lock (gate)
            {
                if (closed) return;
                closed = true;
                queue.Clear();
                Monitor.PulseAll(gate);
            }
            string exit = "chưa thoát";
            try
            {
                if (process.WaitForExit(500)) exit = process.ExitCode.ToString();
            }
            catch (InvalidOperationException) { }
            string detail;
            lock (errors) detail = errors.ToString().Trim();
            LostReason = cause + " (mã thoát adb: " + exit + ")" + (detail.Length > 0 ? " " + detail : "");
            var handler = Lost;
            if (handler != null) handler(this);
        }

        public void Dispose()
        {
            lock (gate)
            {
                closed = true;
                Monitor.PulseAll(gate);
            }
            if (process == null) return;
            try
            {
                if (!process.WaitForExit(1000)) process.Kill();
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }
}
