using System.Collections.Generic;

namespace PhoneMouse
{
    /// <summary>Đổi mã phím Windows (virtual key) sang mã HID.</summary>
    static class HidMap
    {
        static readonly Dictionary<int, byte> keys = Build();

        static Dictionary<int, byte> Build()
        {
            var m = new Dictionary<int, byte>();
            for (int i = 0; i < 26; i++) m[0x41 + i] = (byte)(4 + i);        // A-Z
            for (int i = 1; i <= 9; i++) m[0x30 + i] = (byte)(29 + i);       // 1-9
            m[0x30] = 39;                                                    // 0
            for (int i = 0; i < 12; i++) m[0x70 + i] = (byte)(58 + i);       // F1-F12
            for (int i = 1; i <= 9; i++) m[0x60 + i] = (byte)(88 + i);       // Numpad 1-9
            m[0x60] = 98;

            int[,] others =
            {
                { 0x0D, 40 }, { 0x1B, 41 }, { 0x08, 42 }, { 0x09, 43 }, { 0x20, 44 },
                { 0xBD, 45 }, { 0xBB, 46 }, { 0xDB, 47 }, { 0xDD, 48 }, { 0xDC, 49 },
                { 0xBA, 51 }, { 0xDE, 52 }, { 0xC0, 53 }, { 0xBC, 54 }, { 0xBE, 55 }, { 0xBF, 56 },
                { 0x14, 57 }, { 0x2C, 70 }, { 0x91, 71 }, { 0x13, 72 },
                { 0x2D, 73 }, { 0x24, 74 }, { 0x21, 75 }, { 0x2E, 76 }, { 0x23, 77 }, { 0x22, 78 },
                { 0x27, 79 }, { 0x25, 80 }, { 0x28, 81 }, { 0x26, 82 },
                { 0x90, 83 }, { 0x6F, 84 }, { 0x6A, 85 }, { 0x6D, 86 }, { 0x6B, 87 }, { 0x6E, 99 },
                { 0x5D, 101 }
            };
            for (int i = 0; i < others.GetLength(0); i++) m[others[i, 0]] = (byte)others[i, 1];
            return m;
        }

        /// <summary>Bit của phím bổ trợ trong HID report, 0 nếu không phải phím bổ trợ.</summary>
        public static byte Modifier(int vk)
        {
            switch (vk)
            {
                case 0xA2: return 0x01; // Ctrl trái
                case 0xA0: return 0x02; // Shift trái
                case 0xA4: return 0x04; // Alt trái
                case 0x5B: return 0x08; // Win trái
                case 0xA3: return 0x10;
                case 0xA1: return 0x20;
                case 0xA5: return 0x40;
                case 0x5C: return 0x80;
                default: return 0;
            }
        }

        public static byte Key(int vk, bool extended)
        {
            if (vk == 0x0D && extended) return 88; // Enter trên bàn phím số
            byte usage;
            return keys.TryGetValue(vk, out usage) ? usage : (byte)0;
        }
    }
}
