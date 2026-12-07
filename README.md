# PhoneMouse — dùng chung chuột/bàn phím giữa máy tính và điện thoại Android

## Chuẩn bị điện thoại (một lần)

1. Cài đặt > Giới thiệu điện thoại > bấm **Số bản dựng** 7 lần.
2. Cài đặt > Tuỳ chọn nhà phát triển > bật **Gỡ lỗi USB**.
3. Máy Xiaomi/Redmi/POCO: bật thêm **Gỡ lỗi USB (Cài đặt bảo mật)** nếu chuột không bấm được.

### USB
Cắm cáp, bấm **Cho phép** trên điện thoại. Máy sẽ hiện trong danh sách.

### Wi-Fi (Android 11 trở lên, cùng mạng với máy tính)
1. Bật **Gỡ lỗi không dây** > **Ghép nối thiết bị bằng mã ghép nối**.
2. Trên app bấm **Ghép nối Wi-Fi...**, nhập IP:cổng và mã 6 số đang hiện (chỉ lần đầu).
3. Máy sẽ hiện trong danh sách. Nếu không, bấm **Thêm theo IP...** với IP:cổng ở màn hình
   Gỡ lỗi không dây (cổng này khác cổng ghép nối).

## Dùng

- Chọn máy > **Kết nối**.
- Chọn **Điện thoại nằm bên** nào, rồi đưa chuột vượt qua mép đó để sang điện thoại.
- Đẩy chuột ngược lại để về máy tính, hoặc bấm **Ctrl + Alt + S**.
- Chuột trái = chạm, lăn = cuộn, chuột phải = quay lại (tuỳ máy).

## Giới hạn

- Điểm "quay về máy tính" được **ước lượng**, vì Android không báo vị trí con trỏ.
  Có lúc phải đẩy thêm một chút, hoặc về hơi sớm.
- Khi cửa sổ đang mở chạy quyền Administrator, hãy chạy PhoneMouse bằng quyền Administrator.
- Gõ tiếng Việt trên điện thoại do bàn phím của điện thoại xử lý, không phải Unikey.
- Chưa đồng bộ clipboard, chưa truyền file, mỗi lúc điều khiển một điện thoại.

## Build lại

    powershell -ExecutionPolicy Bypass -File build.ps1

Cần JDK và Android SDK (build-tools, platforms). Trình biên dịch C# có sẵn trong Windows.

| File | Nội dung |
|---|---|
| `src/MainForm.cs` | Giao diện, danh sách điện thoại |
| `src/Adb.cs` | Tìm thiết bị USB / Wi-Fi |
| `src/PhoneLink.cs` | Kết nối, gửi dữ liệu chuột/phím |
| `src/InputRouter.cs` | Bắt chuột/phím, chuyển qua lại |
| `android/MouseServer.java` | Chuột/bàn phím ảo trên điện thoại |
