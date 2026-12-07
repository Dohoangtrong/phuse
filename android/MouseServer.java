import java.io.DataInputStream;
import java.io.EOFException;
import java.io.FileOutputStream;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;

/**
 * Chay tren dien thoai bang app_process (quyen shell, khong can root).
 * Tao chuot / ban phim ao qua /dev/uhid va nhan HID report tu stdin:
 *   [1][7 byte chuot]  hoac  [2][8 byte ban phim]
 * Khi stdin dong (rut cap, tat app) thi thiet bi ao tu bi huy.
 */
public final class MouseServer {
    private static final int UHID_CREATE2 = 11;
    private static final int UHID_INPUT2 = 12;

    // 5 nut, X/Y 16 bit, cuon doc, cuon ngang
    private static final int[] MOUSE_DESC = {
        0x05, 0x01, 0x09, 0x02, 0xA1, 0x01, 0x09, 0x01, 0xA1, 0x00,
        0x05, 0x09, 0x19, 0x01, 0x29, 0x05, 0x15, 0x00, 0x25, 0x01,
        0x95, 0x05, 0x75, 0x01, 0x81, 0x02, 0x95, 0x01, 0x75, 0x03, 0x81, 0x01,
        0x05, 0x01, 0x09, 0x30, 0x09, 0x31, 0x16, 0x01, 0x80, 0x26, 0xFF, 0x7F,
        0x75, 0x10, 0x95, 0x02, 0x81, 0x06,
        0x09, 0x38, 0x15, 0x81, 0x25, 0x7F, 0x75, 0x08, 0x95, 0x01, 0x81, 0x06,
        0x05, 0x0C, 0x0A, 0x38, 0x02, 0x15, 0x81, 0x25, 0x7F, 0x75, 0x08, 0x95, 0x01, 0x81, 0x06,
        0xC0, 0xC0
    };

    private static final int[] KEYBOARD_DESC = {
        0x05, 0x01, 0x09, 0x06, 0xA1, 0x01,
        0x05, 0x07, 0x19, 0xE0, 0x29, 0xE7, 0x15, 0x00, 0x25, 0x01,
        0x75, 0x01, 0x95, 0x08, 0x81, 0x02,
        0x75, 0x08, 0x95, 0x01, 0x81, 0x01,
        0x05, 0x07, 0x19, 0x00, 0x29, 0x65, 0x15, 0x00, 0x25, 0x65,
        0x75, 0x08, 0x95, 0x06, 0x81, 0x00,
        0xC0
    };

    public static void main(String[] args) {
        boolean withKeyboard = args.length > 0 && "keyboard".equals(args[0]);
        try (FileOutputStream mouse = create("PhoneMouse Mouse", 0x0001, MOUSE_DESC);
             FileOutputStream keyboard = withKeyboard
                     ? create("PhoneMouse Keyboard", 0x0002, KEYBOARD_DESC) : null) {
            System.out.println("READY");
            System.out.flush();

            DataInputStream in = new DataInputStream(System.in);
            byte[] mouseReport = new byte[7];
            byte[] keyReport = new byte[8];
            while (true) {
                int type = in.read();
                if (type < 0) {
                    break;
                }
                if (type == 1) {
                    in.readFully(mouseReport);
                    input(mouse, mouseReport);
                } else if (type == 2) {
                    in.readFully(keyReport);
                    if (keyboard != null) {
                        input(keyboard, keyReport);
                    }
                } else {
                    throw new IOException("Goi tin khong hop le: " + type);
                }
            }
        } catch (EOFException e) {
            // may tinh ngat ket noi
        } catch (IOException e) {
            System.out.println("ERROR " + e.getMessage());
            System.out.flush();
            System.exit(1);
        }
    }

    private static FileOutputStream create(String name, int product, int[] desc) throws IOException {
        FileOutputStream out = new FileOutputStream("/dev/uhid");
        // struct uhid_create2_req
        ByteBuffer b = ByteBuffer.allocate(4 + 128 + 64 + 64 + 2 + 2 + 16 + desc.length)
                .order(ByteOrder.nativeOrder());
        b.putInt(UHID_CREATE2);
        b.put(name.getBytes("UTF-8"));
        b.position(4 + 128 + 64 + 64);
        b.putShort((short) desc.length);
        b.putShort((short) 0x06); // BUS_VIRTUAL
        b.putInt(0x1234);         // vendor
        b.putInt(product);
        b.putInt(0);              // version
        b.putInt(0);              // country
        for (int v : desc) {
            b.put((byte) v);
        }
        out.write(b.array());
        return out;
    }

    private static void input(FileOutputStream out, byte[] report) throws IOException {
        ByteBuffer b = ByteBuffer.allocate(4 + 2 + report.length).order(ByteOrder.nativeOrder());
        b.putInt(UHID_INPUT2);
        b.putShort((short) report.length);
        b.put(report);
        out.write(b.array());
    }
}
