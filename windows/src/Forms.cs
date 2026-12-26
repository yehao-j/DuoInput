// 设置窗口（拖动摆放屏幕）、贴边拖放条
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace DuoInput
{
    /// 拖动 Mac 方块摆到笔记本的上下左右
    sealed class LayoutPanel : Panel
    {
        public Side Side;
        bool dragging; Point dragOff; Rectangle mac;
        Rectangle Laptop
        {
            get
            {
                int w = ClientSize.Width / 4, h = (ClientSize.Height - 24) / 3;
                return new Rectangle((ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h);
            }
        }

        public LayoutPanel() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Color.FromArgb(245, 246, 248); BorderStyle = BorderStyle.FixedSingle; }

        Rectangle Snap(Side s)
        {
            Rectangle l = Laptop; int w = l.Width, h = l.Height;
            switch (s)
            {
                case Side.Left: return new Rectangle(l.Left - w - 4, l.Top, w, h);
                case Side.Top: return new Rectangle(l.Left, l.Top - h - 4, w, h);
                case Side.Bottom: return new Rectangle(l.Left, l.Bottom + 4, w, h);
                default: return new Rectangle(l.Right + 4, l.Top, w, h);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (!dragging) mac = Snap(Side);
            Draw(g, Laptop, Color.SeaGreen, "这台笔记本");
            Draw(g, mac, Color.DodgerBlue, "Mac");
        }

        void Draw(Graphics g, Rectangle r, Color c, string t)
        {
            using (Brush b = new SolidBrush(Color.FromArgb(40, c))) g.FillRectangle(b, r);
            using (Pen p = new Pen(c, 2)) g.DrawRectangle(p, r);
            using (Brush b = new SolidBrush(c)) { SizeF sz = g.MeasureString(t, Font); g.DrawString(t, Font, b, r.Left + (r.Width - sz.Width) / 2, r.Top + (r.Height - sz.Height) / 2); }
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (mac.Contains(e.Location)) { dragging = true; dragOff = new Point(e.X - mac.X, e.Y - mac.Y); } }
        protected override void OnMouseMove(MouseEventArgs e) { if (dragging) { mac.Location = new Point(e.X - dragOff.X, e.Y - dragOff.Y); Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!dragging) return; dragging = false;
            Rectangle l = Laptop; Point mc = new Point(mac.Left + mac.Width / 2, mac.Top + mac.Height / 2), lc = new Point(l.Left + l.Width / 2, l.Top + l.Height / 2);
            int dx = mc.X - lc.X, dy = mc.Y - lc.Y;
            Side = Math.Abs(dx) * l.Height >= Math.Abs(dy) * l.Width ? (dx >= 0 ? Side.Right : Side.Left) : (dy >= 0 ? Side.Bottom : Side.Top);
            Invalidate();
        }
    }

    sealed class SettingsForm : Form
    {
        static SettingsForm open;
        public static void ShowOnce() { if (open != null && !open.IsDisposed) { open.Activate(); return; } open = new SettingsForm(); open.Show(); }

        LayoutPanel layout; CheckBox swap, corners, invV, invH, cText, cImg, cFiles, debug; TrackBar speed, scroll; ComboBox crossMod; NumericUpDown limit; TextBox addrs;
        Label speedL, scrollL;

        readonly Button mouseButton = new Button();
        readonly Label mouseStatus = new Label();
        int mouseState = -1;

        SettingsForm()
        {
            SuspendLayout();
            Settings s = Settings.Current;
            Text = "DuoInput 设置"; StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Microsoft YaHei UI", 9);
            ClientSize = new Size(800, 520);

            layout = new LayoutPanel { Side = s.PeerSide, Dock = DockStyle.Fill, MinimumSize = new Size(0, 180) };
            var screens = Section(Heading("屏幕摆放"), layout, Hint("拖动蓝色方块，调整 Mac 相对笔记本的位置"));
            screens.RowStyles[1] = new RowStyle(SizeType.Percent, 100);

            swap = Chk("Windows 的 Ctrl 和 Mac 的 ⌘ 互换（推荐）", s.swapCtrlCmd);
            corners = Chk("屏幕四个角不穿越（防误碰）", s.blockCorners);
            crossMod = new ComboBox { Font = Font, DropDownStyle = ComboBoxStyle.DropDownList, Width = 124 };
            crossMod.Items.AddRange(new object[] { "不用按", "Shift", "Ctrl", "Alt" });
            crossMod.SelectedIndex = Array.IndexOf(new string[] { "none", "shift", "ctrl", "alt" }, s.crossModifier); if (crossMod.SelectedIndex < 0) crossMod.SelectedIndex = 0;

            cText = Chk("文字", s.clipText); cImg = Chk("图片", s.clipImage); cFiles = Chk("文件和文件夹", s.clipFiles);
            limit = new NumericUpDown { Minimum = 1, Maximum = 1024 * 1024, Width = 108 };
            limit.Value = Math.Max(1, Math.Min(limit.Maximum, s.fileLimitMB));
            var options = Section(Heading("键盘与跨屏"), swap, corners, Row(Lbl("穿越时要按住"), crossMod),
                Heading("剪贴板同步"), Row(cText, cImg, cFiles), Row(Lbl("文件大小上限（MB）"), limit));

            speedL = Lbl(""); speed = Bar(s.mouseSpeed);
            scrollL = Lbl(""); scroll = Bar(s.scrollSpeed);
            EventHandler upd = delegate
            {
                speedL.Text = "鼠标速度 ×" + (speed.Value / 10.0).ToString("0.0");
                scrollL.Text = "滚轮速度 ×" + (scroll.Value / 10.0).ToString("0.0");
            };
            speed.ValueChanged += upd; scroll.ValueChanged += upd; upd(null, null);
            invV = Chk("滚轮上下反向", s.invertScrollV); invH = Chk("滚轮左右反向", s.invertScrollH);
            var mouse = Section(Heading("鼠标与滚轮（Mac 控制本机时）"), Row(speedL, speed), Row(scrollL, scroll), Row(invV, invH));

            addrs = new TextBox { Text = string.Join(", ", s.peerAddrs.ToArray()), Dock = DockStyle.Top };
            debug = Chk("调试口（127.0.0.1:24811，只给测试用）", s.debugPort);
            debug.Enabled = Program.DebugAllowed;
            var network = Section(Heading("Mac 的地址"), Hint("用逗号分隔，局域网在前，Tailscale 在后"), addrs, debug);

            var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, MinimumSize = new Size(640, 0), ColumnCount = 2, Padding = new Padding(8, 6, 8, 10) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.Controls.AddRange(new Control[] { screens, options, mouse, network });
            var body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = SystemColors.Window };
            body.Controls.Add(grid);

            mouseButton.Size = new Size(136, 34); mouseButton.Text = "虚拟鼠标"; mouseButton.Enabled = false;
            mouseButton.Click += delegate { UpdateMouse(true); };
            mouseStatus.AutoSize = true; mouseStatus.Dock = DockStyle.Fill; mouseStatus.TextAlign = ContentAlignment.MiddleLeft;
            Shown += delegate { UpdateMouse(false); };
            Button ok = new Button { Text = "保存", Size = new Size(94, 34) }; ok.Click += delegate { Save(); Close(); };
            Button cancel = new Button { Text = "取消", Size = ok.Size }; cancel.Click += delegate { Close(); };
            var footer = Row(mouseButton, mouseStatus, ok, cancel);
            footer.Dock = DockStyle.Bottom; footer.Padding = new Padding(22, 14, 22, 14);
            Controls.Add(body); Controls.Add(footer); AcceptButton = ok; CancelButton = cancel;
            ResumeLayout(true);

            // 按缩放后的实际内容定初始高度。小屏只滚动设置区，保留底部操作。
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size frame = Size - ClientSize;
            int minWidth = grid.MinimumSize.Width + SystemInformation.VerticalScrollBarWidth + frame.Width;
            if (area.Width < minWidth)
            {
                grid.MinimumSize = Size.Empty;
                grid.ColumnStyles.RemoveAt(1);
                grid.ColumnCount = 1;
                minWidth = area.Width;
            }
            MinimumSize = new Size(minWidth, Math.Min(area.Height, ClientSize.Height * 2 / 3 + frame.Height));
            Size = new Size(Math.Min(area.Width, Width), Math.Min(area.Height, grid.Height + footer.Height + frame.Height));
        }

        async void UpdateMouse(bool clicked)
        {
            bool install = mouseState == VirtualMouse.Missing;
            bool change = clicked && (install || mouseState == VirtualMouse.Ready || mouseState == VirtualMouse.Incomplete);
            mouseButton.Enabled = false;
            mouseStatus.Text = change ? (install ? "正在安装…" : "正在卸载…") : "正在检测…";
            try
            {
                if (change)
                {
                    int result = await Task.Run(() => SystemHelper.RunElevated(install ? "--mouse-install" : "--mouse-remove"));
                    if (IsDisposed) return;
                    if (result == -1 || result == VirtualMouse.Cancelled) return;
                    if (result == VirtualMouse.Restart || result == VirtualMouse.Incomplete) { mouseState = result; return; }
                    mouseStatus.Text = "正在检测…";
                }
                mouseState = await Task.Run(() => VirtualMouse.Status());
            }
            catch (Exception e) { Log.W("虚拟鼠标：" + e.Message); mouseState = 1; }
            finally
            {
                if (!IsDisposed) ShowMouseState();
            }
        }

        void ShowMouseState()
        {
            mouseButton.Enabled = true;
            switch (mouseState)
            {
                case VirtualMouse.Ready: mouseButton.Text = "卸载虚拟鼠标"; mouseStatus.Text = "已就绪"; break;
                case VirtualMouse.Missing: mouseButton.Text = "安装虚拟鼠标"; mouseStatus.Text = "未安装"; break;
                case VirtualMouse.Incomplete: mouseButton.Text = "清理虚拟鼠标"; mouseStatus.Text = "安装不完整"; break;
                case VirtualMouse.Restart: mouseButton.Text = "重新检测"; mouseStatus.Text = "请重启 Windows"; break;
                case VirtualMouse.Unsupported: mouseButton.Text = "虚拟鼠标"; mouseButton.Enabled = false; mouseStatus.Text = "此系统不支持"; break;
                default: mouseButton.Text = "重新检测"; mouseStatus.Text = "检测失败，请查看日志"; break;
            }
        }

        static Label Lbl(string t) { return new Label { Text = t, AutoSize = true, Anchor = AnchorStyles.Left }; }
        Label Heading(string t) { Label l = Lbl(t); l.Font = new Font(Font, FontStyle.Bold); return l; }
        static Label Hint(string t) { Label l = Lbl(t); l.ForeColor = SystemColors.GrayText; return l; }
        static CheckBox Chk(string t, bool v) { return new CheckBox { Text = t, Checked = v, AutoSize = true, Anchor = AnchorStyles.Left }; }

        static TrackBar Bar(double v)
        {
            return new TrackBar { Minimum = 3, Maximum = 30, TickFrequency = 3, Value = Math.Max(3, Math.Min(30, (int)Math.Round(v * 10))),
                AutoSize = false, Height = 36, Dock = DockStyle.Fill };
        }

        static TableLayoutPanel Section(params Control[] items)
        {
            var panel = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(14, 12, 14, 6) };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < items.Length; i++)
            {
                Control item = items[i];
                item.Margin = new Padding(0, i == 0 ? 0 : item.Font.Bold ? 20 : 10, 0, 0);
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                panel.Controls.Add(item, 0, i);
            }
            return panel;
        }

        // 文字和按钮按内容占位，滑块和状态文字填满剩余宽度。
        static TableLayoutPanel Row(params Control[] items)
        {
            var row = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, ColumnCount = items.Length, RowCount = 1 };
            for (int i = 0; i < items.Length; i++)
            {
                Control item = items[i];
                item.Margin = new Padding(0, 0, i == items.Length - 1 ? 0 : 14, 0);
                if (item.Dock == DockStyle.Fill) row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                else { item.Anchor = AnchorStyles.Left; row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); }
                row.Controls.Add(item, i, 0);
            }
            return row;
        }

        void Save()
        {
            Settings s = Settings.Current;
            string newSide = Screens.SideName(layout.Side);
            bool layoutChanged = newSide != s.peerSide || swap.Checked != s.swapCtrlCmd;
            s.peerSide = newSide; s.swapCtrlCmd = swap.Checked; s.blockCorners = corners.Checked;
            s.crossModifier = new string[] { "none", "shift", "ctrl", "alt" }[Math.Max(0, crossMod.SelectedIndex)];
            s.mouseSpeed = speed.Value / 10.0; s.scrollSpeed = scroll.Value / 10.0; s.invertScrollV = invV.Checked; s.invertScrollH = invH.Checked;
            s.clipText = cText.Checked; s.clipImage = cImg.Checked; s.clipFiles = cFiles.Checked; s.fileLimitMB = (long)limit.Value;
            List<string> l = new List<string>();
            foreach (string a in addrs.Text.Split(new char[] { ',', '，', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries)) if (!l.Contains(a.Trim())) l.Add(a.Trim());
            if (l.Count > 0) s.peerAddrs = l;
            bool debugChanged = s.debugPort != debug.Checked; s.debugPort = debug.Checked;
            if (layoutChanged) s.layoutRev = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            s.Save();
            if (layoutChanged) Peer.SendConfig();
            if (debugChanged) { if (s.debugPort && Program.DebugAllowed) DebugPort.Start(); else DebugPort.Stop(); }
            Log.I("设置已保存：Mac 在 " + s.peerSide);
        }
    }

    /// 左键拖着东西贴到朝向 Mac 的那条边时出现的细条，文件拖进来松手就发到 Mac
    sealed class DropStrip : Form
    {
        [DllImport("shell32.dll")] static extern void DragAcceptFiles(IntPtr hwnd, bool accept);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint DragQueryFile(IntPtr hDrop, uint i, StringBuilder buf, uint len);
        [DllImport("shell32.dll")] static extern void DragFinish(IntPtr hDrop);
        [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr hwnd, uint msg, uint action, IntPtr p);

        static DropStrip strip; static Form hint; static Timer hideTimer;
        /// 接到文件后交给谁：主程序里直接发 Mac；拖放小进程里交回主程序
        public static Action<string[]> OnFiles = delegate (string[] f) { Clip.SendDrop(f); };

        DropStrip()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; BackColor = Color.DodgerBlue; Opacity = 0.55; StartPosition = FormStartPosition.Manual;
            // 资源管理器走 OLE 拖放：注册标准拖放目标（只靠 DragAcceptFiles/WM_DROPFILES 实测接不到）
            AllowDrop = true;
            DragEnter += delegate (object s, DragEventArgs e) { e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; };
            DragOver += delegate (object s, DragEventArgs e) { e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; };
            DragDrop += delegate (object s, DragEventArgs e)
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                Hide(); if (hint != null) hint.Hide();
                if (files != null && files.Length > 0) OnFiles(files);
            };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x80 | 0x8; return cp; } } // NOACTIVATE | TOOLWINDOW | TOPMOST

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DragAcceptFiles(Handle, true);
            // 本程序以管理员身份运行时，让资源管理器（普通权限）能把文件拖进来
            ChangeWindowMessageFilterEx(Handle, 0x233, 1, IntPtr.Zero); ChangeWindowMessageFilterEx(Handle, 0x4A, 1, IntPtr.Zero); ChangeWindowMessageFilterEx(Handle, 0x49, 1, IntPtr.Zero);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x233)
            {
                List<string> files = new List<string>();
                uint n = DragQueryFile(m.WParam, 0xFFFFFFFF, null, 0);
                for (uint i = 0; i < n; i++) { StringBuilder sb = new StringBuilder(1024); DragQueryFile(m.WParam, i, sb, 1024); files.Add(sb.ToString()); }
                DragFinish(m.WParam);
                Hide(); if (hint != null) hint.Hide();
                if (files.Count > 0) OnFiles(files.ToArray());
                return;
            }
            base.WndProc(ref m);
        }

        public static void ShowAt(Mon m, Side side)
        {
            if (m == null) return;
            const int W = 16; RECT r = m.R;
            Rectangle b;
            switch (side)
            {
                case Side.Left: b = new Rectangle(r.Left, r.Top, W, r.Bottom - r.Top); break;
                case Side.Top: b = new Rectangle(r.Left, r.Top, r.Right - r.Left, W); break;
                case Side.Bottom: b = new Rectangle(r.Left, r.Bottom - W, r.Right - r.Left, W); break;
                default: b = new Rectangle(r.Right - W, r.Top, W, r.Bottom - r.Top); break;
            }
            if (DropHelper.Show(b, side)) { Log.I("拖到边缘：蓝条交给拖放小窗口显示"); return; }   // 管理员身份时由普通身份的小窗口接（资源管理器拖不进管理员窗口）
            Log.I("拖到边缘：主程序自己显示蓝条");
            Tray.Ui(delegate { ShowRect(b, side); });
        }

        /// 在当前 UI 线程上显示蓝条
        public static void ShowRect(Rectangle b, Side side)
        {
            if (strip == null) { strip = new DropStrip(); hideTimer = new Timer(); hideTimer.Interval = 1500; hideTimer.Tick += delegate { hideTimer.Stop(); strip.Hide(); if (hint != null) hint.Hide(); }; }
            hideTimer.Stop();
            strip.Bounds = b; strip.Show();
            ShowHint(b, side);
        }

        /// 在当前 UI 线程上：1.5 秒后收起
        public static void HideLater() { if (hideTimer != null) { hideTimer.Stop(); hideTimer.Start(); } }
        static void ShowHint(Rectangle strip, Side side)
        {
            if (hint == null)
            {
                hint = new HintForm();
            }
            Size sz = new Size(220, 34);
            Point p;
            switch (side)
            {
                case Side.Left: p = new Point(strip.Right + 6, strip.Top + strip.Height / 2 - 17); break;
                case Side.Top: p = new Point(strip.Left + strip.Width / 2 - 110, strip.Bottom + 6); break;
                case Side.Bottom: p = new Point(strip.Left + strip.Width / 2 - 110, strip.Top - 40); break;
                default: p = new Point(strip.Left - 226, strip.Top + strip.Height / 2 - 17); break;
            }
            hint.Bounds = new Rectangle(p, sz); hint.Show();
        }

        public static void HideSoon() { DropHelper.HideSoon(); Tray.Ui(delegate { HideLater(); }); }

        sealed class HintForm : Form
        {
            public HintForm()
            {
                FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; BackColor = Color.FromArgb(30, 30, 30); Opacity = 0.9; StartPosition = FormStartPosition.Manual;
                Label l = new Label(); l.Text = "把文件拖到蓝条上松手 → 发到 Mac"; l.ForeColor = Color.White; l.Dock = DockStyle.Fill; l.TextAlign = ContentAlignment.MiddleCenter;
                l.Font = new Font("Microsoft YaHei UI", 9); Controls.Add(l);
            }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x80 | 0x8 | 0x20; return cp; } } // + TRANSPARENT（点击穿透）
        }
    }
}
