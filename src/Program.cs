using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace phuse
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        /// <summary>Tham số để mở thẳng xuống khay (dùng khi chạy cùng Windows).</summary>
        public const string TrayArgument = "--tray";

        [STAThread]
        static void Main(string[] args)
        {
            bool first;
            using (new Mutex(true, "phuse.SingleInstance", out first))
            using (var showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, "phuse.Show"))
            {
                if (!first)
                {
                    showRequest.Set(); // bản đang chạy sẽ mở cửa sổ của nó lên
                    return;
                }
                // toạ độ chuột phải là pixel thật trên mọi màn hình
                SetProcessDpiAwarenessContext((IntPtr)(-4));
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var form = new MainForm(Array.IndexOf(args, TrayArgument) >= 0);
                RegisteredWaitHandle waiting = ThreadPool.RegisterWaitForSingleObject(
                    showRequest, (state, timedOut) => form.RequestRestore(), null, Timeout.Infinite, false);
                Application.Run(form);
                waiting.Unregister(null);
            }
        }
    }
}
