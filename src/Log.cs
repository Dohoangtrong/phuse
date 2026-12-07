using System;
using System.IO;
using System.Text;

namespace phuse
{
    /// <summary>Nhật ký phuse.log cạnh chương trình, để biết vì sao mất kết nối.</summary>
    static class Log
    {
        static readonly object gate = new object();
        static readonly string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "phuse.log");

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
