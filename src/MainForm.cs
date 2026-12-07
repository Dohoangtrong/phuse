using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PhoneMouse
{
    class MainForm : Form
    {
        readonly ListView list = new ListView();
        readonly Button connectButton = new Button();
        readonly Button disconnectButton = new Button();
        readonly Button refreshButton = new Button();
        readonly Button addressButton = new Button();
        readonly Button pairButton = new Button();
        readonly ComboBox sideBox = new ComboBox();
        readonly TrackBar speedBar = new TrackBar();
        readonly Label speedLabel = new Label();
        readonly CheckBox edgeBox = new CheckBox();
        readonly CheckBox keyboardBox = new CheckBox();
        readonly Label status = new Label();
        readonly Timer timer = new Timer();
        readonly Banner banner = new Banner();

        InputRouter router;
        bool refreshing, busy;
        string shownDevices = "";
        string wanted;          // serial cần tự kết nối lại sau khi bị đứt
        bool wantedKeyboard;

        public MainForm()
        {
            Text = "PhoneMouse - Chia sẻ chuột với Android";
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(640, 470);
            MinimumSize = new Size(656, 480);
            StartPosition = FormStartPosition.CenterScreen;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            root.Controls.Add(new Label { Text = "Danh sách điện thoại Android", AutoSize = true });

            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.MultiSelect = false;
            list.HideSelection = false;
            list.Columns.Add("Tên máy", 180);
            list.Columns.Add("Địa chỉ / Serial", 210);
            list.Columns.Add("Kiểu", 60);
            list.Columns.Add("Trạng thái", 150);
            list.SelectedIndexChanged += (s, e) => UpdateButtons();
            list.DoubleClick += (s, e) => ConnectSelected();
            root.Controls.Add(list);

            var buttons = Row();
            Setup(connectButton, "Kết nối", (s, e) => ConnectSelected());
            Setup(disconnectButton, "Ngắt", (s, e) =>
            {
                wanted = null;
                Log.Write("Người dùng bấm Ngắt");
                Disconnect("Đã ngắt kết nối.");
                UpdateButtons();
            });
            Setup(refreshButton, "Làm mới", (s, e) => RefreshDevices());
            Setup(addressButton, "Thêm theo IP...", (s, e) => AddByAddress());
            Setup(pairButton, "Ghép nối Wi-Fi...", (s, e) => Pair());
            buttons.Controls.AddRange(new Control[] { connectButton, disconnectButton, refreshButton, addressButton, pairButton });
            root.Controls.Add(buttons);

            var options = Row();
            options.Controls.Add(new Label { Text = "Điện thoại nằm bên", AutoSize = true, Margin = new Padding(3, 8, 3, 0) });
            sideBox.DropDownStyle = ComboBoxStyle.DropDownList;
            sideBox.Items.AddRange(new object[] { "Trái", "Phải", "Trên", "Dưới" });
            sideBox.SelectedIndex = (int)Side.Right;
            sideBox.Width = 80;
            sideBox.SelectedIndexChanged += (s, e) =>
            {
                router.ToPc();
                router.Side = (Side)sideBox.SelectedIndex;
            };
            options.Controls.Add(sideBox);
            options.Controls.Add(new Label { Text = "Tốc độ", AutoSize = true, Margin = new Padding(15, 8, 3, 0) });
            speedBar.Minimum = 3;
            speedBar.Maximum = 30;
            speedBar.Value = 10;
            speedBar.TickStyle = TickStyle.None;
            speedBar.AutoSize = false;
            speedBar.Size = new Size(120, 30);
            speedBar.ValueChanged += (s, e) =>
            {
                router.Sensitivity = speedBar.Value / 10.0;
                speedLabel.Text = router.Sensitivity.ToString("0.0") + "x";
            };
            options.Controls.Add(speedBar);
            speedLabel.Text = "1.0x";
            speedLabel.AutoSize = true;
            speedLabel.Margin = new Padding(0, 8, 3, 0);
            options.Controls.Add(speedLabel);
            edgeBox.Text = "Chuyển khi chạm mép màn hình";
            edgeBox.Checked = true;
            edgeBox.AutoSize = true;
            edgeBox.CheckedChanged += (s, e) => router.EdgeSwitch = edgeBox.Checked;
            options.Controls.Add(edgeBox);
            keyboardBox.Text = "Chia sẻ cả bàn phím (áp dụng khi kết nối)";
            keyboardBox.Checked = true;
            keyboardBox.AutoSize = true;
            options.Controls.Add(keyboardBox);
            root.Controls.Add(options);

            status.AutoSize = true;
            status.MaximumSize = new Size(610, 0);
            status.ForeColor = Color.DimGray;
            status.Margin = new Padding(3, 8, 3, 0);
            root.Controls.Add(status);
            Controls.Add(root);

            router = new InputRouter();
            router.Switched += onPhone =>
            {
                // làm sau khi hook trả về để không làm chậm chuột
                BeginInvoke((Action)(() =>
                {
                    if (router.OnPhone) banner.ShowOnTop();
                    else banner.Hide();
                }));
                if (onPhone) RefreshScreenSize(router.Link);
            };

            SystemEvents.SessionSwitch += OnSessionSwitch;

            timer.Interval = 3000;
            timer.Tick += (s, e) => RefreshDevices();
            Shown += (s, e) =>
            {
                status.Text = "Cắm cáp USB (đã bật Gỡ lỗi USB) hoặc dùng Gỡ lỗi không dây, rồi chọn máy và bấm Kết nối.";
                timer.Start();
                RefreshDevices();
            };
            UpdateButtons();
        }

        static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0) };
        }

        static void Setup(Button button, string text, EventHandler click)
        {
            button.Text = text;
            button.AutoSize = true;
            button.Padding = new Padding(6, 2, 6, 2);
            button.Click += click;
        }

        Device Selected
        {
            get { return list.SelectedItems.Count > 0 ? (Device)list.SelectedItems[0].Tag : null; }
        }

        void UpdateButtons()
        {
            Device d = Selected;
            bool connected = router != null && router.Link != null;
            connectButton.Enabled = !busy && d != null && (d.Ready || d.State == "found") &&
                                    !(connected && router.Link.Device.Serial == d.Serial);
            disconnectButton.Enabled = !busy && (connected || wanted != null);
            addressButton.Enabled = pairButton.Enabled = !busy;
        }

        async void RefreshDevices()
        {
            if (refreshing) return;
            refreshing = true;
            try
            {
                List<Device> devices = await Task.Run(() => Adb.ListDevices());
                if (!IsDisposed)
                {
                    Show(devices);
                    Reconnect(devices);
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                timer.Stop();
                status.Text = "Không tìm thấy adb.exe. Hãy cài Android platform-tools hoặc chép adb.exe cạnh chương trình.";
            }
            finally
            {
                refreshing = false;
            }
        }

        void Show(List<Device> devices)
        {
            string active = router.Link == null ? null : router.Link.Device.Serial;
            var key = new StringBuilder(active);
            foreach (Device d in devices) key.Append('|').Append(d.Serial).Append(d.State).Append(d.Name);
            if (key.ToString() == shownDevices) return; // tránh nhấp nháy
            shownDevices = key.ToString();

            string selected = Selected == null ? null : Selected.Serial;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (Device d in devices)
            {
                string state = d.Serial == active ? "Đang chia sẻ chuột"
                    : d.State == "device" ? "Sẵn sàng"
                    : d.State == "found" ? "Tìm thấy trong mạng"
                    : d.State == "unauthorized" ? "Bấm Cho phép trên máy"
                    : "Ngoại tuyến";
                var item = new ListViewItem(new[] { d.Name, d.Serial, d.Wireless ? "Wi-Fi" : "USB", state }) { Tag = d };
                if (d.Serial == active) item.ForeColor = Color.Green;
                list.Items.Add(item);
                if (d.Serial == selected || (selected == null && devices.Count == 1)) item.Selected = true;
            }
            list.EndUpdate();
            UpdateButtons();
        }

        void ConnectSelected()
        {
            Device d = Selected;
            if (busy || d == null || !connectButton.Enabled) return;
            wanted = null;
            ConnectTo(d, keyboardBox.Checked, false);
        }

        void Reconnect(List<Device> devices)
        {
            if (wanted == null || busy || router.Link != null) return;
            Device d = devices.Find(x => x.Serial == wanted && (x.Ready || x.State == "found"));
            if (d != null) ConnectTo(d, wantedKeyboard, true);
            else if (Prompt.IsAddress(wanted))
            {
                string address = wanted;
                Task.Run(() => Adb.Run("connect " + address, 5000)); // Wi-Fi: thử nối lại adb
            }
        }

        /// <param name="automatic">Tự kết nối lại: thất bại thì không hiện hộp thoại, lần sau thử tiếp.</param>
        async void ConnectTo(Device d, bool keyboard, bool automatic)
        {
            SetBusy(true, (automatic ? "Đang tự kết nối lại " : "Đang kết nối ") + d.Name + "...");
            try
            {
                Disconnect(null);
                PhoneLink link = await Task.Run(() =>
                {
                    Device target = d;
                    if (d.State == "found")
                    {
                        string output = Adb.Run("connect " + d.Serial);
                        target = Adb.ParseDevices(Adb.Run("devices -l")).Find(x => x.Serial == d.Serial && x.Ready);
                        if (target == null)
                            throw new System.IO.IOException(output + "\nNếu là lần đầu, hãy bấm \"Ghép nối Wi-Fi...\" trước.");
                    }
                    return PhoneLink.Connect(target, keyboard);
                });
                link.Lost += OnLost;
                router.Link = link;
                wanted = null;
                Log.Write((automatic ? "Đã tự kết nối lại " : "Đã kết nối ") + link.Device.Name + " " + link.Device.Serial);
                if (link.IsClosed) OnLost(link); // đứt ngay trong lúc đang kết nối
                status.Text = "Đã kết nối " + link.Device.Name + ". Đưa chuột qua mép đã chọn để sang điện thoại; " +
                              "đẩy ngược lại để về. Phím tắt: Ctrl + Alt + S.";
            }
            catch (Exception ex)
            {
                status.Text = "Kết nối thất bại.";
                Log.Write("Kết nối thất bại " + d.Serial + ": " + ex.Message);
                if (!automatic) MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                SetBusy(false, null);
                RefreshDevices();
            }
        }

        void Disconnect(string message)
        {
            PhoneLink link = router.Link;
            if (link == null) return;
            router.Link = null; // trả chuột về máy tính trước
            link.Dispose();
            if (message != null) status.Text = message;
            shownDevices = "";
            UpdateButtons();
            RefreshDevices();
        }

        void OnLost(PhoneLink link)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)(() =>
            {
                if (router.Link != link) return;
                wanted = link.Device.Serial;
                wantedKeyboard = link.Keyboard;
                Log.Write("MẤT KẾT NỐI " + wanted + ": " + link.LostReason);
                Disconnect("Mất kết nối với " + link.Device.Name + ", đang tự kết nối lại... (" + link.LostReason + ")");
                // ghi thêm adb còn thấy máy không: phân biệt rớt cáp/mạng với lỗi chương trình
                Task.Run(() => Log.Write("adb devices lúc mất kết nối: " + Adb.Run("devices -l", 5000)));
            }));
        }

        static void RefreshScreenSize(PhoneLink link)
        {
            if (link != null) Task.Run(() => link.RefreshScreen()); // phòng khi đã xoay màn hình
        }

        void SetBusy(bool value, string message)
        {
            busy = value;
            UseWaitCursor = value;
            if (message != null) status.Text = message;
            UpdateButtons();
        }

        async void RunAdb(string arguments, string progress)
        {
            SetBusy(true, progress);
            try
            {
                status.Text = await Task.Run(() => Adb.Run(arguments, 20000));
            }
            finally
            {
                SetBusy(false, null);
                RefreshDevices();
            }
        }

        void AddByAddress()
        {
            string[] values = Prompt.Ask(this, "Thêm điện thoại theo IP", "IP:cổng (vd 192.168.1.20:5555)");
            if (values == null) return;
            string address = values[0];
            if (!Prompt.IsAddress(address)) { status.Text = "Địa chỉ không hợp lệ."; return; }
            RunAdb("connect " + address, "Đang kết nối " + address + "...");
        }

        void Pair()
        {
            string[] values = Prompt.Ask(this, "Ghép nối (Gỡ lỗi không dây > Ghép nối bằng mã)",
                "IP:cổng ghép nối trên điện thoại", "Mã ghép nối 6 số");
            if (values == null) return;
            if (!Prompt.IsAddress(values[0]) || !System.Text.RegularExpressions.Regex.IsMatch(values[1], @"^\d{6}$"))
            {
                status.Text = "IP:cổng hoặc mã ghép nối không hợp lệ.";
                return;
            }
            RunAdb("pair " + values[0] + " " + values[1], "Đang ghép nối...");
        }

        void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (IsHandleCreated) BeginInvoke((Action)(() => router.Reset()));
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            Log.Write("Đóng chương trình");
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            PhoneLink link = router.Link;
            router.Dispose();
            if (link != null) link.Dispose();
            banner.Dispose();
            base.OnFormClosed(e);
        }
    }

    /// <summary>Dải thông báo nhỏ khi chuột đang ở điện thoại, không cướp focus.</summary>
    class Banner : Form
    {
        public Banner()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(30, 30, 30);
            Opacity = 0.9;
            AutoScaleMode = AutoScaleMode.Dpi;
            Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f),
                Text = "Đang điều khiển điện thoại  -  Ctrl + Alt + S để quay lại"
            });
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008; // NOACTIVATE | TOOLWINDOW | TOPMOST
                return p;
            }
        }

        public void ShowOnTop()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            using (Graphics g = CreateGraphics())
                Size = new Size((int)(430 * g.DpiX / 96), (int)(36 * g.DpiY / 96));
            Location = new Point(area.X + (area.Width - Width) / 2, area.Y + 10);
            Show();
        }
    }

    static class Prompt
    {
        public static bool IsAddress(string text)
        {
            return System.Text.RegularExpressions.Regex.IsMatch(text, @"^[A-Za-z0-9.\-]+:\d{1,5}$");
        }

        /// <summary>Hộp thoại nhập một hoặc nhiều dòng; trả null nếu bấm Huỷ.</summary>
        public static string[] Ask(IWin32Window owner, string title, params string[] labels)
        {
            using (var form = new Form())
            {
                form.Text = title;
                form.Font = new Font("Segoe UI", 9.5f);
                form.AutoScaleDimensions = new SizeF(96, 96);
                form.AutoScaleMode = AutoScaleMode.Dpi;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.MaximizeBox = form.MinimizeBox = false;
                form.StartPosition = FormStartPosition.CenterParent;
                form.ClientSize = new Size(380, 55 * labels.Length + 55);

                var boxes = new TextBox[labels.Length];
                for (int i = 0; i < labels.Length; i++)
                {
                    form.Controls.Add(new Label { Text = labels[i], AutoSize = true, Location = new Point(12, 10 + i * 55) });
                    boxes[i] = new TextBox { Location = new Point(12, 32 + i * 55), Width = 356 };
                    form.Controls.Add(boxes[i]);
                }
                int y = 55 * labels.Length + 15;
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(212, y), Size = new Size(75, 28) };
                var cancel = new Button { Text = "Huỷ", DialogResult = DialogResult.Cancel, Location = new Point(293, y), Size = new Size(75, 28) };
                form.Controls.Add(ok);
                form.Controls.Add(cancel);
                form.AcceptButton = ok;
                form.CancelButton = cancel;

                if (form.ShowDialog(owner) != DialogResult.OK) return null;
                return Array.ConvertAll(boxes, b => b.Text.Trim());
            }
        }
    }
}
