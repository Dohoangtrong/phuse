using System;
using System.IO;
using System.Text;

namespace PhoneMouse
{
    /// <summary>Nhật ký phonemouse.log cạnh chương trình, để biết vì sao mất kết nối.</summary>
    static class Log
    {
        static readonly object gate = new object();
        static readonly string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "phonemouse.log");

        public static void Write(string message)
        {
            try
            {
                lock (gate)
                    File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + message + Environment.NewLine, Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
