using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MyRes
{
    internal static class NativeMethods
    {
        public const int ENUM_CURRENT_SETTINGS = -1;
        public const int CDS_UPDATEREGISTRY = 0x00000001;
        public const int DISP_CHANGE_SUCCESSFUL = 0;
        public const int DISP_CHANGE_RESTART = 1;
        public const int DM_PELSWIDTH = 0x00080000;
        public const int DM_PELSHEIGHT = 0x00100000;

        public const uint SPI_SETLOGICALDPIOVERRIDE = 0x009F;
        public const uint SPIF_UPDATEINIFILE = 0x01;
        public const uint SPIF_SENDCHANGE = 0x02;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int ChangeDisplaySettings(ref DEVMODE devMode, int flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        [DllImport("shcore.dll")]
        public static extern int SetProcessDpiAwareness(int awareness);
    }

    public class MainForm : Form
    {
        private readonly string iniPath;
        private readonly Dictionary<string, string> presets = new Dictionary<string, string>();
        private readonly Dictionary<string, int> dpiMap = new Dictionary<string, int>
        {
            { "100%", 96 },
            { "125%", 120 },
            { "150%", 144 },
            { "175%", 168 },
            { "200%", 192 },
            { "225%", 216 },
            { "250%", 240 }
        };

        private Label lblStatus;
        private ComboBox cmbRes;
        private ComboBox cmbDpi;
        private ListBox lstPresets;

        public MainForm()
        {
            iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MyRes.ini");
            InitializeUI();
            LoadOrInitIni();
            RefreshStatus();
            RefreshPresetsList();
        }

        private void InitializeUI()
        {
            Text = "MyRes - 分辨率与缩放快捷切换";
            Size = new Size(520, 500);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            // 当前状态
            var grpStatus = new GroupBox
            {
                Text = "当前显示状态",
                Location = new Point(12, 10),
                Size = new Size(480, 58)
            };
            lblStatus = new Label
            {
                Location = new Point(12, 24),
                Size = new Size(456, 22),
                Text = "正在读取..."
            };
            grpStatus.Controls.Add(lblStatus);
            Controls.Add(grpStatus);

            // 自定义切换
            var grpManual = new GroupBox
            {
                Text = "自定义切换",
                Location = new Point(12, 76),
                Size = new Size(480, 68)
            };
            var lblRes = new Label { Text = "分辨率:", Location = new Point(12, 28), AutoSize = true };
            cmbRes = new ComboBox
            {
                Location = new Point(70, 25),
                Width = 140
            };
            foreach (var res in GetSupportedResolutions())
            {
                cmbRes.Items.Add(res);
            }
            if (cmbRes.Items.Count > 0) cmbRes.SelectedIndex = 0;

            var lblDpi = new Label { Text = "缩放:", Location = new Point(224, 28), AutoSize = true };
            cmbDpi = new ComboBox
            {
                Location = new Point(270, 25),
                Width = 85,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            foreach (var k in dpiMap.Keys) cmbDpi.Items.Add(k);
            cmbDpi.SelectedItem = GetCurrentDpiPercent();

            var btnApply = new Button
            {
                Text = "立即应用",
                Location = new Point(372, 23),
                Size = new Size(94, 28)
            };
            btnApply.Click += (s, e) => ApplyResAndDpi(cmbRes.Text.Trim(), cmbDpi.Text.Trim());

            grpManual.Controls.AddRange(new Control[] { lblRes, cmbRes, lblDpi, cmbDpi, btnApply });
            Controls.Add(grpManual);

            // 快捷预设
            var grpPresets = new GroupBox
            {
                Text = "快捷预设 (保存在 MyRes.ini)",
                Location = new Point(12, 152),
                Size = new Size(480, 230)
            };
            lstPresets = new ListBox
            {
                Location = new Point(12, 24),
                Size = new Size(456, 155)
            };
            lstPresets.DoubleClick += (s, e) => ApplySelectedPreset();

            var ctxMenu = new ContextMenuStrip();
            var menuRename = new ToolStripMenuItem("重命名");
            menuRename.Click += (s, e) => RenameSelectedPreset();
            var menuDelete = new ToolStripMenuItem("删除");
            menuDelete.Click += (s, e) => DeleteSelectedPreset();
            ctxMenu.Items.AddRange(new ToolStripItem[] { menuRename, menuDelete });
            lstPresets.ContextMenuStrip = ctxMenu;
            lstPresets.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Right)
                {
                    int idx = lstPresets.IndexFromPoint(e.Location);
                    if (idx >= 0) lstPresets.SelectedIndex = idx;
                }
            };

            var btnApplyPreset = new Button
            {
                Text = "一键切换选中",
                Location = new Point(12, 188),
                Size = new Size(115, 28)
            };
            btnApplyPreset.Click += (s, e) => ApplySelectedPreset();

            var btnSavePreset = new Button
            {
                Text = "保存当前为预设",
                Location = new Point(135, 188),
                Size = new Size(125, 28)
            };
            btnSavePreset.Click += (s, e) => AddPresetDialog();

            var btnDelPreset = new Button
            {
                Text = "删除选中",
                Location = new Point(268, 188),
                Size = new Size(95, 28)
            };
            btnDelPreset.Click += (s, e) => DeleteSelectedPreset();

            grpPresets.Controls.AddRange(new Control[] { lstPresets, btnApplyPreset, btnSavePreset, btnDelPreset });
            Controls.Add(grpPresets);

            // 系统操作
            var grpSys = new GroupBox
            {
                Text = "系统操作（修改缩放后可一键注销生效）",
                Location = new Point(12, 390),
                Size = new Size(480, 62)
            };
            var btnLogoff = new Button
            {
                Text = "一键注销",
                Location = new Point(12, 23),
                Size = new Size(100, 28)
            };
            btnLogoff.Click += (s, e) =>
            {
                if (MessageBox.Show("确定要立即注销当前 Windows 会话吗？", "确认注销", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    Process.Start("shutdown", "/l");
                }
            };

            var btnReboot = new Button
            {
                Text = "一键重启",
                Location = new Point(122, 23),
                Size = new Size(100, 28)
            };
            btnReboot.Click += (s, e) =>
            {
                if (MessageBox.Show("确定要立即重启电脑吗？", "确认重启", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                {
                    Process.Start("shutdown", "/r /t 0");
                }
            };

            var lblIni = new Label
            {
                Text = "配置: MyRes.ini",
                Location = new Point(365, 29),
                AutoSize = true,
                ForeColor = Color.Gray
            };

            grpSys.Controls.AddRange(new Control[] { btnLogoff, btnReboot, lblIni });
            Controls.Add(grpSys);
        }

        private List<string> GetSupportedResolutions()
        {
            var set = new HashSet<string>();
            var list = new List<Tuple<int, int>>();
            var dm = new NativeMethods.DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(NativeMethods.DEVMODE));
            int i = 0;
            while (NativeMethods.EnumDisplaySettings(null, i, ref dm))
            {
                if (dm.dmPelsWidth >= 800 && dm.dmPelsHeight >= 600)
                {
                    string key = dm.dmPelsWidth + "x" + dm.dmPelsHeight;
                    if (set.Add(key))
                    {
                        list.Add(Tuple.Create(dm.dmPelsWidth, dm.dmPelsHeight));
                    }
                }
                i++;
            }
            list.Sort((a, b) =>
            {
                int cmp = b.Item1.CompareTo(a.Item1);
                return cmp != 0 ? cmp : b.Item2.CompareTo(a.Item2);
            });

            var result = new List<string>();
            foreach (var item in list) result.Add(item.Item1 + "x" + item.Item2);
            return result;
        }

        private Tuple<int, int> GetCurrentResolution()
        {
            var dm = new NativeMethods.DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(NativeMethods.DEVMODE));
            if (NativeMethods.EnumDisplaySettings(null, NativeMethods.ENUM_CURRENT_SETTINGS, ref dm))
            {
                return Tuple.Create(dm.dmPelsWidth, dm.dmPelsHeight);
            }
            return Tuple.Create(Screen.PrimaryScreen.Bounds.Width, Screen.PrimaryScreen.Bounds.Height);
        }

        private string GetCurrentDpiPercent()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("LogPixels");
                        if (val != null)
                        {
                            int logPixels = Convert.ToInt32(val);
                            int pct = (int)(Math.Round((logPixels / 96.0) * 100.0 / 25.0) * 25);
                            string s = pct + "%";
                            if (dpiMap.ContainsKey(s)) return s;
                        }
                    }
                }
            }
            catch { }
            return "100%";
        }

        private void RefreshStatus()
        {
            var res = GetCurrentResolution();
            string dpi = GetCurrentDpiPercent();
            lblStatus.Text = string.Format("当前分辨率: {0} x {1}    |    当前缩放(注册表): {2}", res.Item1, res.Item2, dpi);
        }

        private void LoadOrInitIni()
        {
            presets.Clear();
            if (!File.Exists(iniPath))
            {
                presets["办公高清"] = "2560x1440,125%";
                presets["游戏性能"] = "1920x1080,100%";
                presets["4K超清"] = "3840x2160,150%";
                SaveIni();
                return;
            }

            foreach (string rawLine in File.ReadAllLines(iniPath, Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("[") || line.StartsWith(";") || line.StartsWith("#"))
                    continue;
                int eq = line.IndexOf('=');
                if (eq > 0)
                {
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (!string.IsNullOrEmpty(k)) presets[k] = v;
                }
            }
        }

        private void SaveIni()
        {
            var sb = new StringBuilder();
            sb.AppendLine("[Presets]");
            foreach (var kv in presets)
            {
                sb.AppendLine(kv.Key + "=" + kv.Value);
            }
            File.WriteAllText(iniPath, sb.ToString(), Encoding.UTF8);
        }

        private void RefreshPresetsList()
        {
            lstPresets.Items.Clear();
            foreach (var kv in presets)
            {
                lstPresets.Items.Add(kv.Key + "  ->  " + kv.Value);
            }
        }

        private void ApplySelectedPreset()
        {
            if (lstPresets.SelectedIndex < 0)
            {
                MessageBox.Show("请先选择一个预设", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int idx = 0;
            foreach (var kv in presets)
            {
                if (idx == lstPresets.SelectedIndex)
                {
                    string[] parts = kv.Value.Split(',');
                    if (parts.Length == 2)
                    {
                        ApplyResAndDpi(parts[0].Trim(), parts[1].Trim());
                    }
                    else
                    {
                        MessageBox.Show("预设格式错误: " + kv.Value, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return;
                }
                idx++;
            }
        }

        private void ApplyResAndDpi(string resStr, string dpiStr)
        {
            string[] parts = resStr.ToLower().Split('x');
            int w, h;
            if (parts.Length != 2 || !int.TryParse(parts[0], out w) || !int.TryParse(parts[1], out h))
            {
                MessageBox.Show("分辨率格式无效: " + resStr + "（例如 1920x1080）", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var dm = new NativeMethods.DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(NativeMethods.DEVMODE));
            string msgRes;
            bool okRes = false;
            if (!NativeMethods.EnumDisplaySettings(null, NativeMethods.ENUM_CURRENT_SETTINGS, ref dm))
            {
                msgRes = "无法获取当前显示设置";
            }
            else
            {
                dm.dmPelsWidth = w;
                dm.dmPelsHeight = h;
                dm.dmFields = NativeMethods.DM_PELSWIDTH | NativeMethods.DM_PELSHEIGHT;
                int ret = NativeMethods.ChangeDisplaySettings(ref dm, NativeMethods.CDS_UPDATEREGISTRY);
                if (ret == NativeMethods.DISP_CHANGE_SUCCESSFUL)
                {
                    okRes = true;
                    msgRes = string.Format("分辨率已切换为 {0}x{1}", w, h);
                }
                else if (ret == NativeMethods.DISP_CHANGE_RESTART)
                {
                    okRes = true;
                    msgRes = string.Format("分辨率已设为 {0}x{1}，需要重启电脑生效", w, h);
                }
                else
                {
                    msgRes = string.Format("切换分辨率失败 (错误码: {0})", ret);
                }
            }

            bool okDpi = false;
            string msgDpi;
            int logPixels;
            if (!dpiMap.TryGetValue(dpiStr, out logPixels))
            {
                msgDpi = "不支持的缩放比例: " + dpiStr;
            }
            else
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                    {
                        key.SetValue("Win8DpiScaling", 1, RegistryValueKind.DWord);
                        key.SetValue("LogPixels", logPixels, RegistryValueKind.DWord);
                    }
                    NativeMethods.SystemParametersInfo(
                        NativeMethods.SPI_SETLOGICALDPIOVERRIDE,
                        0,
                        IntPtr.Zero,
                        NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDCHANGE
                    );
                    okDpi = true;
                    msgDpi = string.Format("缩放已设为 {0}（注销或重启后完全生效）", dpiStr);
                }
                catch (Exception ex)
                {
                    msgDpi = "修改缩放失败: " + ex.Message;
                }
            }

            RefreshStatus();
            MessageBox.Show(msgRes + "\n" + msgDpi, okRes && okDpi ? "完成" : "部分失败",
                MessageBoxButtons.OK, okRes && okDpi ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private void AddPresetDialog()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "保存为快捷预设";
                dlg.Size = new Size(320, 145);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;

                var lbl = new Label { Text = "预设名称:", Location = new Point(15, 15), AutoSize = true };
                var txt = new TextBox { Text = "预设_" + cmbRes.Text.Trim(), Location = new Point(15, 38), Width = 270 };
                var btnOk = new Button { Text = "保存", DialogResult = DialogResult.OK, Location = new Point(110, 72), Width = 80 };
                dlg.Controls.AddRange(new Control[] { lbl, txt, btnOk });
                dlg.AcceptButton = btnOk;

                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(txt.Text))
                {
                    presets[txt.Text.Trim()] = cmbRes.Text.Trim() + "," + cmbDpi.Text.Trim();
                    SaveIni();
                    RefreshPresetsList();
                }
            }
        }

        private void RenameSelectedPreset()
        {
            if (lstPresets.SelectedIndex < 0) return;
            int idx = 0;
            string oldKey = null;
            foreach (var kv in presets)
            {
                if (idx == lstPresets.SelectedIndex)
                {
                    oldKey = kv.Key;
                    break;
                }
                idx++;
            }
            if (oldKey == null) return;

            using (var dlg = new Form())
            {
                dlg.Text = "重命名预设";
                dlg.Size = new Size(320, 145);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;

                var lbl = new Label { Text = "新名称:", Location = new Point(15, 15), AutoSize = true };
                var txt = new TextBox { Text = oldKey, Location = new Point(15, 38), Width = 270 };
                var btnOk = new Button { Text = "确定", DialogResult = DialogResult.OK, Location = new Point(110, 72), Width = 80 };
                dlg.Controls.AddRange(new Control[] { lbl, txt, btnOk });
                dlg.AcceptButton = btnOk;

                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(txt.Text))
                {
                    string newKey = txt.Text.Trim();
                    if (newKey == oldKey) return;
                    if (presets.ContainsKey(newKey))
                    {
                        MessageBox.Show("该预设名称已存在！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    // 保持原有顺序重建字典
                    var updated = new Dictionary<string, string>();
                    foreach (var kv in presets)
                    {
                        updated[kv.Key == oldKey ? newKey : kv.Key] = kv.Value;
                    }
                    presets.Clear();
                    foreach (var kv in updated) presets[kv.Key] = kv.Value;

                    SaveIni();
                    RefreshPresetsList();
                }
            }
        }

        private void DeleteSelectedPreset()
        {
            if (lstPresets.SelectedIndex < 0) return;
            int idx = 0;
            string targetKey = null;
            foreach (var kv in presets)
            {
                if (idx == lstPresets.SelectedIndex)
                {
                    targetKey = kv.Key;
                    break;
                }
                idx++;
            }
            if (targetKey != null && MessageBox.Show("确定要删除预设“" + targetKey + "”吗？", "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                presets.Remove(targetKey);
                SaveIni();
                RefreshPresetsList();
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try { NativeMethods.SetProcessDpiAwareness(1); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
