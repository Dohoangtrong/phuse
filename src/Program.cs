using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace PhoneMouse
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [STAThread]
        static void Main()
        {
            bool first;
            using (new Mutex(true, "PhoneMouse.SingleInstance", out first))
            {
                if (!first)
                {
                    MessageBox.Show("PhoneMouse đang chạy rồi.");
                    return;
                }
                // toạ độ chuột phải là pixel thật trên mọi màn hình
                SetProcessDpiAwarenessContext((IntPtr)(-4));
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
        }
    }
}
