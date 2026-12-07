using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PhoneMouse
{
    enum Side { Left, Right, Top, Bottom }

    /// <summary>
    /// Hook chuột và bàn phím toàn hệ thống. Bình thường cho đi qua Windows;
    /// khi đang "ở điện thoại" thì chặn lại và gửi sang điện thoại.
    /// Mọi hàm ở đây chạy trên luồng giao diện.
    /// </summary>
    class InputRouter : IDisposable
    {
        const int WH_KEYBOARD_LL = 13, WH_MOUSE_LL = 14;
        const int WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
        const int WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202,
                  WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205, WM_MBUTTONDOWN = 0x207,
                  WM_MBUTTONUP = 0x208, WM_MOUSEWHEEL = 0x20A, WM_XBUTTONDOWN = 0x20B,
                  WM_XBUTTONUP = 0x20C, WM_MOUSEHWHEEL = 0x20E;
        const int HotkeyVk = 0x53; // S
        const double ReturnPush = 80; // số pixel phải đẩy thêm vào mép để quay về

        [StructLayout(LayoutKind.Sequential)]
        struct MouseData { public int X, Y; public int Data; public int Flags; public int Time; public IntPtr Extra; }

        [StructLayout(LayoutKind.Sequential)]
        struct KeyData { public int Vk; public int Scan; public int Flags; public int Time; public IntPtr Extra; }

        delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, int thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);

        readonly HookProc mouseProc, keyboardProc; // giữ tham chiếu để GC không thu hồi
        IntPtr mouseHook, keyboardHook;

        PhoneLink link;
        bool onPhone;

        // trạng thái phía máy tính (nút/phím Windows đã nhận "nhấn xuống")
        int pcButtons;
        readonly HashSet<int> pcKeys = new HashSet<int>();

        // trạng thái phía điện thoại
        int phoneButtons;
        byte phoneModifiers;
        readonly List<byte> phoneKeys = new List<byte>();
        readonly HashSet<int> sentVks = new HashSet<int>();
        int wheelRest, panRest;
        double restX, restY;

        // ước lượng vị trí con trỏ điện thoại theo trục vuông góc với mép
        double depth, push;
        Point anchor, leftAt;
        readonly Stopwatch clock = Stopwatch.StartNew();
        double lastMove;

        public Side Side = Side.Right;
        public double Sensitivity = 1.0;
        public bool EdgeSwitch = true;

        public bool OnPhone { get { return onPhone; } }
        public event Action<bool> Switched;

        public InputRouter()
        {
            mouseProc = MouseHook;
            keyboardProc = KeyboardHook;
            IntPtr module = GetModuleHandle(null);
            mouseHook = SetWindowsHookEx(WH_MOUSE_LL, mouseProc, module, 0);
            keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, keyboardProc, module, 0);
            if (mouseHook == IntPtr.Zero || keyboardHook == IntPtr.Zero)
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        public PhoneLink Link
        {
            get { return link; }
            set
            {
                if (onPhone) ToPc();
                link = value;
            }
        }

        public void Toggle()
        {
            if (onPhone) ToPc();
            else ToPhone(Cursor.Position);
        }

        void ToPhone(Point from)
        {
            if (link == null || onPhone) return;
            leftAt = from;
            Rectangle screen = Screen.PrimaryScreen.Bounds;
            anchor = new Point(screen.X + screen.Width / 2, screen.Y + screen.Height / 2);
            SetCursorPos(anchor.X, anchor.Y);

            onPhone = true;
            phoneButtons = 0;
            phoneModifiers = 0;
            phoneKeys.Clear();
            sentVks.Clear();
            wheelRest = panRest = 0;
            restX = restY = depth = push = 0;

            // đẩy con trỏ điện thoại sát vào mép giáp với máy tính
            const int far = 30000;
            link.SendMouse(0,
                Side == Side.Right ? -far : Side == Side.Left ? far : 0,
                Side == Side.Bottom ? -far : Side == Side.Top ? far : 0, 0, 0);

            var handler = Switched;
            if (handler != null) handler(true);
        }

        public void ToPc()
        {
            if (!onPhone) return;
            onPhone = false;
            if (link != null)
            {
                // nhả hết để điện thoại không bị kẹt nút/phím
                link.SendMouse(0, 0, 0, 0, 0);
                link.SendKeyboard(0, new byte[0]);
            }
            SetCursorPos(leftAt.X, leftAt.Y);
            var handler = Switched;
            if (handler != null) handler(false);
        }

        bool AtEdge(int x, int y, out Point inside)
        {
            Rectangle v = SystemInformation.VirtualScreen;
            inside = new Point(
                Math.Max(v.Left + 3, Math.Min(v.Right - 4, x)),
                Math.Max(v.Top + 3, Math.Min(v.Bottom - 4, y)));
            switch (Side)
            {
                case Side.Left: return x < v.Left;
                case Side.Right: return x >= v.Right;   // chỉ khi đẩy quá mép
                case Side.Top: return y < v.Top;
                default: return y >= v.Bottom;
            }
        }

        IntPtr MouseHook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code < 0) return CallNextHookEx(mouseHook, code, wParam, lParam);

            int message = wParam.ToInt32();
            var data = (MouseData)Marshal.PtrToStructure(lParam, typeof(MouseData));

            int button = 0;
            bool down = false;
            switch (message)
            {
                case WM_LBUTTONDOWN: button = 1; down = true; break;
                case WM_LBUTTONUP: button = 1; break;
                case WM_RBUTTONDOWN: button = 2; down = true; break;
                case WM_RBUTTONUP: button = 2; break;
                case WM_MBUTTONDOWN: button = 4; down = true; break;
                case WM_MBUTTONUP: button = 4; break;
                case WM_XBUTTONDOWN: button = (data.Data >> 16) == 1 ? 8 : 16; down = true; break;
                case WM_XBUTTONUP: button = (data.Data >> 16) == 1 ? 8 : 16; break;
            }

            if (!onPhone)
            {
                if (button != 0) pcButtons = down ? pcButtons | button : pcButtons & ~button;
                Point inside;
                // không chuyển khi đang giữ chuột (đang kéo thả)
                if (message == WM_MOUSEMOVE && EdgeSwitch && link != null && pcButtons == 0 &&
                    AtEdge(data.X, data.Y, out inside))
                {
                    ToPhone(inside);
                    return (IntPtr)1;
                }
                return CallNextHookEx(mouseHook, code, wParam, lParam);
            }

            if (button != 0)
            {
                // nút được nhấn trước khi chuyển: để Windows nhận sự kiện nhả
                if (!down && (pcButtons & button) != 0)
                {
                    pcButtons &= ~button;
                    return CallNextHookEx(mouseHook, code, wParam, lParam);
                }
                phoneButtons = down ? phoneButtons | button : phoneButtons & ~button;
                link.SendMouse(phoneButtons, 0, 0, 0, 0);
            }
            else if (message == WM_MOUSEWHEEL || message == WM_MOUSEHWHEEL)
            {
                int delta = (short)(data.Data >> 16);
                bool vertical = message == WM_MOUSEWHEEL;
                int total = (vertical ? wheelRest : panRest) + delta;
                int notches = total / 120;
                if (vertical) wheelRest = total - notches * 120;
                else panRest = total - notches * 120;
                if (notches != 0)
                    link.SendMouse(phoneButtons, 0, 0, vertical ? notches : 0, vertical ? 0 : notches);
            }
            else if (message == WM_MOUSEMOVE)
            {
                Move(data.X - anchor.X, data.Y - anchor.Y);
            }
            return (IntPtr)1;
        }

        void Move(int rawX, int rawY)
        {
            if (rawX == 0 && rawY == 0) return;
            double x = rawX * Sensitivity + restX;
            double y = rawY * Sensitivity + restY;
            int dx = (int)x, dy = (int)y;
            restX = x - dx;
            restY = y - dy;
            if (dx != 0 || dy != 0) link.SendMouse(phoneButtons, dx, dy, 0, 0);

            // Android tự tăng tốc con trỏ (1x..3x theo tốc độ) nên nhân thêm hệ số tương tự
            double now = clock.Elapsed.TotalSeconds;
            double elapsed = Math.Max(0.004, Math.Min(0.1, now - lastMove));
            lastMove = now;
            double speed = Math.Sqrt((double)dx * dx + (double)dy * dy) / elapsed;
            double boost = 1 + 2 * Math.Max(0, Math.Min(1, (speed - 500) / 2500));

            double away = Side == Side.Right ? dx : Side == Side.Left ? -dx :
                          Side == Side.Bottom ? dy : -dy;
            Size phone = link.Screen;
            double max = (Side == Side.Left || Side == Side.Right) ? phone.Width : phone.Height;
            double next = depth + away * boost;

            if (next < 0 && phoneButtons == 0) push += -next;
            else if (away > 0) push = 0;
            depth = Math.Max(0, Math.Min(max, next));

            if (EdgeSwitch && push > ReturnPush) ToPc();
        }

        IntPtr KeyboardHook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code < 0) return CallNextHookEx(keyboardHook, code, wParam, lParam);

            var data = (KeyData)Marshal.PtrToStructure(lParam, typeof(KeyData));
            int message = wParam.ToInt32();
            bool down = message == WM_KEYDOWN || message == WM_SYSKEYDOWN;
            bool injected = (data.Flags & 0x10) != 0;
            int vk = data.Vk;

            // phím tắt Ctrl + Alt + S
            if (down && vk == HotkeyVk && link != null && Held(0xA2, 0xA3) && Held(0xA4, 0xA5))
            {
                Toggle();
                return (IntPtr)1;
            }

            if (!onPhone)
            {
                if (down) pcKeys.Add(vk);
                else pcKeys.Remove(vk);
                return CallNextHookEx(keyboardHook, code, wParam, lParam);
            }

            // phím nhấn trước khi chuyển: để Windows nhận sự kiện nhả
            if (!down && pcKeys.Remove(vk)) return CallNextHookEx(keyboardHook, code, wParam, lParam);

            // không chia sẻ bàn phím thì phím vẫn gõ trên máy tính
            if (!link.Keyboard) return CallNextHookEx(keyboardHook, code, wParam, lParam);

            if (injected) return (IntPtr)1;

            if (down) sentVks.Add(vk);
            else sentVks.Remove(vk);

            byte modifier = HidMap.Modifier(vk);
            if (modifier != 0)
            {
                phoneModifiers = down ? (byte)(phoneModifiers | modifier) : (byte)(phoneModifiers & ~modifier);
            }
            else
            {
                byte usage = HidMap.Key(vk, (data.Flags & 0x01) != 0);
                if (usage == 0) return (IntPtr)1;
                if (!down) phoneKeys.Remove(usage);
                else if (!phoneKeys.Contains(usage)) phoneKeys.Add(usage);
            }
            link.SendKeyboard(phoneModifiers, phoneKeys);
            return (IntPtr)1;
        }

        bool Held(int left, int right)
        {
            return pcKeys.Contains(left) || pcKeys.Contains(right) ||
                   (onPhone && (sentVks.Contains(left) || sentVks.Contains(right)));
        }

        /// <summary>Quên trạng thái phím sau khi khoá máy / đổi phiên.</summary>
        public void Reset()
        {
            ToPc();
            pcKeys.Clear();
            pcButtons = 0;
        }

        public void Dispose()
        {
            ToPc();
            if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook);
            if (keyboardHook != IntPtr.Zero) UnhookWindowsHookEx(keyboardHook);
            mouseHook = keyboardHook = IntPtr.Zero;
        }
    }
}
