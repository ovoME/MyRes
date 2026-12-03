import configparser
import ctypes
import os
import subprocess
import sys
import tkinter as tk
from ctypes import wintypes
from tkinter import messagebox, ttk

# Windows API 常量
ENUM_CURRENT_SETTINGS = -1
CDS_UPDATEREGISTRY = 0x00000001
DISP_CHANGE_SUCCESSFUL = 0
DISP_CHANGE_RESTART = 1

SPI_SETLOGICALDPIOVERRIDE = 0x009F
SPIF_UPDATEINIFILE = 0x01
SPIF_SENDCHANGE = 0x02

DPI_OPTIONS = {
    "100%": 96,
    "125%": 120,
    "150%": 144,
    "175%": 168,
    "200%": 192,
    "225%": 216,
    "250%": 240,
}


class DEVMODEW(ctypes.Structure):
    _fields_ = [
        ("dmDeviceName", wintypes.WCHAR * 32),
        ("dmSpecVersion", wintypes.WORD),
        ("dmDriverVersion", wintypes.WORD),
        ("dmSize", wintypes.WORD),
        ("dmDriverExtra", wintypes.WORD),
        ("dmFields", wintypes.DWORD),
        ("dmPositionX", wintypes.LONG),
        ("dmPositionY", wintypes.LONG),
        ("dmDisplayOrientation", wintypes.DWORD),
        ("dmDisplayFixedOutput", wintypes.DWORD),
        ("dmColor", wintypes.SHORT),
        ("dmDuplex", wintypes.SHORT),
        ("dmYResolution", wintypes.SHORT),
        ("dmTTOption", wintypes.SHORT),
        ("dmCollate", wintypes.SHORT),
        ("dmFormName", wintypes.WCHAR * 32),
        ("dmLogPixels", wintypes.WORD),
        ("dmBitsPerPel", wintypes.DWORD),
        ("dmPelsWidth", wintypes.DWORD),
        ("dmPelsHeight", wintypes.DWORD),
        ("dmDisplayFlags", wintypes.DWORD),
        ("dmDisplayFrequency", wintypes.DWORD),
        ("dmICMMethod", wintypes.DWORD),
        ("dmICMIntent", wintypes.DWORD),
        ("dmMediaType", wintypes.DWORD),
        ("dmDitherType", wintypes.DWORD),
        ("dmReserved1", wintypes.DWORD),
        ("dmReserved2", wintypes.DWORD),
        ("dmPanningWidth", wintypes.DWORD),
        ("dmPanningHeight", wintypes.DWORD),
    ]


def get_app_dir() -> str:
    """获取当前 exe 或脚本所在目录"""
    if getattr(sys, "frozen", False):
        return os.path.dirname(os.path.abspath(sys.executable))
    return os.path.dirname(os.path.abspath(__file__))


INI_PATH = os.path.join(get_app_dir(), "MyRes.ini")


def get_current_resolution() -> tuple[int, int]:
    """获取当前主显示器分辨率"""
    user32 = ctypes.windll.user32
    dm = DEVMODEW()
    dm.dmSize = ctypes.sizeof(DEVMODEW)
    if user32.EnumDisplaySettingsW(None, ENUM_CURRENT_SETTINGS, ctypes.byref(dm)):
        return dm.dmPelsWidth, dm.dmPelsHeight
    return user32.GetSystemMetrics(0), user32.GetSystemMetrics(1)


def get_supported_resolutions() -> list[tuple[int, int]]:
    """枚举当前显示器支持的分辨率（去重并降序排列）"""
    user32 = ctypes.windll.user32
    dm = DEVMODEW()
    dm.dmSize = ctypes.sizeof(DEVMODEW)
    resolutions = set()
    i = 0
    while user32.EnumDisplaySettingsW(None, i, ctypes.byref(dm)):
        if dm.dmPelsWidth >= 800 and dm.dmPelsHeight >= 600:
            resolutions.add((dm.dmPelsWidth, dm.dmPelsHeight))
        i += 1
    return sorted(resolutions, key=lambda r: (r[0], r[1]), reverse=True)


def set_resolution(width: int, height: int) -> tuple[bool, str]:
    """修改主显示器分辨率"""
    user32 = ctypes.windll.user32
    dm = DEVMODEW()
    dm.dmSize = ctypes.sizeof(DEVMODEW)
    if not user32.EnumDisplaySettingsW(None, ENUM_CURRENT_SETTINGS, ctypes.byref(dm)):
        return False, "无法获取当前显示设置"

    dm.dmPelsWidth = width
    dm.dmPelsHeight = height
    dm.dmFields = 0x00080000 | 0x00100000  # DM_PELSWIDTH | DM_PELSHEIGHT

    res = user32.ChangeDisplaySettingsW(ctypes.byref(dm), CDS_UPDATEREGISTRY)
    if res == DISP_CHANGE_SUCCESSFUL:
        return True, f"分辨率已切换为 {width}x{height}"
    if res == DISP_CHANGE_RESTART:
        return True, f"分辨率已设为 {width}x{height}，需要重启电脑生效"
    return False, f"切换分辨率失败 (错误码: {res})"


def get_current_dpi_percent() -> str:
    """读取当前系统 DPI 缩放百分比"""
    try:
        import winreg

        with winreg.OpenKey(
            winreg.HKEY_CURRENT_USER, r"Control Panel\Desktop"
        ) as key:
            log_pixels, _ = winreg.QueryValueEx(key, "LogPixels")
            pct = round((log_pixels / 96) * 100 / 25) * 25
            return f"{pct}%"
    except Exception:
        return "100%"


def set_dpi_scale(percent_str: str) -> tuple[bool, str]:
    """修改系统 DPI 缩放（写入注册表，注销或重启后完全生效）"""
    if percent_str not in DPI_OPTIONS:
        return False, f"不支持的缩放比例: {percent_str}"
    log_pixels = DPI_OPTIONS[percent_str]
    try:
        import winreg

        with winreg.OpenKey(
            winreg.HKEY_CURRENT_USER,
            r"Control Panel\Desktop",
            0,
            winreg.KEY_SET_VALUE,
        ) as key:
            winreg.SetValueEx(key, "Win8DpiScaling", 0, winreg.REG_DWORD, 1)
            winreg.SetValueEx(key, "LogPixels", 0, winreg.REG_DWORD, log_pixels)

        # 通知系统参数更新
        ctypes.windll.user32.SystemParametersInfoW(
            SPI_SETLOGICALDPIOVERRIDE,
            0,
            0,
            SPIF_UPDATEINIFILE | SPIF_SENDCHANGE,
        )
        return True, f"缩放已设为 {percent_str}（注销或重启后完全生效）"
    except Exception as e:
        return False, f"修改缩放失败: {e}"


class MyResApp:
    def __init__(self, root: tk.Tk):
        self.root = root
        self.root.title("MyRes - 分辨率与缩放快捷切换")
        self.root.geometry("500x480")
        self.root.resizable(False, False)

        self.config = configparser.ConfigParser()
        self.load_or_init_ini()

        self._build_ui()
        self.refresh_status()
        self.refresh_presets_list()

    def load_or_init_ini(self):
        if not os.path.exists(INI_PATH):
            self.config["Presets"] = {
                "办公高清": "2560x1440,125%",
                "游戏性能": "1920x1080,100%",
                "4K超清": "3840x2160,150%",
            }
            self.save_ini()
        else:
            self.config.read(INI_PATH, encoding="utf-8")
            if "Presets" not in self.config:
                self.config["Presets"] = {}

    def save_ini(self):
        with open(INI_PATH, "w", encoding="utf-8") as f:
            self.config.write(f)

    def _build_ui(self):
        pad = {"padx": 12, "pady": 6}

        # 当前状态栏
        status_frame = ttk.LabelFrame(self.root, text="当前显示状态", padding=10)
        status_frame.pack(fill="x", **pad)
        self.status_label = ttk.Label(status_frame, text="正在读取...", font=("Microsoft YaHei UI", 10))
        self.status_label.pack(anchor="w")

        # 手动切换区
        manual_frame = ttk.LabelFrame(self.root, text="自定义切换", padding=10)
        manual_frame.pack(fill="x", **pad)

        row1 = ttk.Frame(manual_frame)
        row1.pack(fill="x", pady=4)
        ttk.Label(row1, text="分辨率:").pack(side="left")
        res_list = [f"{w}x{h}" for w, h in get_supported_resolutions()]
        self.res_var = tk.StringVar(value=res_list[0] if res_list else "1920x1080")
        self.res_combo = ttk.Combobox(row1, textvariable=self.res_var, values=res_list, width=16)
        self.res_combo.pack(side="left", padx=8)

        ttk.Label(row1, text="缩放:").pack(side="left", padx=(10, 0))
        self.dpi_var = tk.StringVar(value=get_current_dpi_percent())
        self.dpi_combo = ttk.Combobox(
            row1,
            textvariable=self.dpi_var,
            values=list(DPI_OPTIONS.keys()),
            state="readonly",
            width=8,
        )
        self.dpi_combo.pack(side="left", padx=8)

        ttk.Button(row1, text="立即应用", command=self.apply_manual).pack(side="right")

        # 预设管理区
        preset_frame = ttk.LabelFrame(self.root, text="快捷预设 (保存在 MyRes.ini)", padding=10)
        preset_frame.pack(fill="both", expand=True, **pad)

        self.preset_listbox = tk.Listbox(preset_frame, height=8, font=("Microsoft YaHei UI", 10))
        self.preset_listbox.pack(fill="both", expand=True, pady=(0, 8))
        self.preset_listbox.bind("<Double-1>", lambda e: self.apply_selected_preset())

        btn_row = ttk.Frame(preset_frame)
        btn_row.pack(fill="x")
        ttk.Button(btn_row, text="一键切换选中", command=self.apply_selected_preset).pack(side="left", padx=(0, 6))
        ttk.Button(btn_row, text="保存当前为预设", command=self.add_preset_dialog).pack(side="left", padx=6)
        ttk.Button(btn_row, text="删除选中", command=self.delete_selected_preset).pack(side="left", padx=6)

        # 系统电源区
        sys_frame = ttk.LabelFrame(self.root, text="系统操作（修改缩放后可一键注销生效）", padding=10)
        sys_frame.pack(fill="x", **pad)

        ttk.Button(sys_frame, text="一键注销", command=self.logoff).pack(side="left", padx=(0, 10))
        ttk.Button(sys_frame, text="一键重启", command=self.reboot).pack(side="left")
        ttk.Label(sys_frame, text=f"配置: {os.path.basename(INI_PATH)}", foreground="gray").pack(side="right")

    def refresh_status(self):
        w, h = get_current_resolution()
        dpi = get_current_dpi_percent()
        self.status_label.config(text=f"当前分辨率: {w} x {h}    |    当前缩放(注册表): {dpi}")

    def refresh_presets_list(self):
        self.preset_listbox.delete(0, tk.END)
        for name, val in self.config["Presets"].items():
            self.preset_listbox.insert(tk.END, f"{name}  ->  {val}")

    def apply_manual(self):
        res_str = self.res_var.get().strip().lower()
        dpi_str = self.dpi_var.get().strip()
        self._apply_res_and_dpi(res_str, dpi_str)

    def apply_selected_preset(self):
        sel = self.preset_listbox.curselection()
        if not sel:
            messagebox.showinfo("提示", "请先选择一个预设")
            return
        name = list(self.config["Presets"].keys())[sel[0]]
        val = self.config["Presets"][name]
        try:
            res_str, dpi_str = [x.strip() for x in val.split(",")]
            self._apply_res_and_dpi(res_str, dpi_str)
        except Exception:
            messagebox.showerror("错误", f"预设格式错误: {val}，应为 宽x高,缩放%")

    def _apply_res_and_dpi(self, res_str: str, dpi_str: str):
        try:
            w, h = [int(x) for x in res_str.lower().split("x")]
        except Exception:
            messagebox.showerror("错误", f"分辨率格式无效: {res_str}（例如 1920x1080）")
            return

        ok_res, msg_res = set_resolution(w, h)
        ok_dpi, msg_dpi = set_dpi_scale(dpi_str)
        self.refresh_status()

        if ok_res and ok_dpi:
            messagebox.showinfo("完成", f"{msg_res}\n{msg_dpi}")
        else:
            messagebox.showwarning("部分失败", f"{msg_res}\n{msg_dpi}")

    def add_preset_dialog(self):
        win = tk.Toplevel(self.root)
        win.title("保存为快捷预设")
        win.geometry("300x130")
        win.resizable(False, False)
        win.transient(self.root)
        win.grab_set()

        ttk.Label(win, text="预设名称:").pack(pady=(12, 4))
        name_var = tk.StringVar(value=f"预设_{self.res_var.get()}")
        entry = ttk.Entry(win, textvariable=name_var, width=28)
        entry.pack(pady=4)
        entry.focus()

        def on_save():
            name = name_var.get().strip()
            if not name:
                return
            self.config["Presets"][name] = f"{self.res_var.get().strip()},{self.dpi_var.get().strip()}"
            self.save_ini()
            self.refresh_presets_list()
            win.destroy()

        ttk.Button(win, text="保存", command=on_save).pack(pady=10)

    def delete_selected_preset(self):
        sel = self.preset_listbox.curselection()
        if not sel:
            return
        name = list(self.config["Presets"].keys())[sel[0]]
        if messagebox.askyesno("确认删除", f"确定要删除预设“{name}”吗？"):
            del self.config["Presets"][name]
            self.save_ini()
            self.refresh_presets_list()

    def logoff(self):
        if messagebox.askyesno("确认注销", "确定要立即注销当前 Windows 会话吗？"):
            subprocess.run(["shutdown", "/l"], check=False)

    def reboot(self):
        if messagebox.askyesno("确认重启", "确定要立即重启电脑吗？"):
            subprocess.run(["shutdown", "/r", "/t", "0"], check=False)


def main():
    try:
        ctypes.windll.shcore.SetProcessDpiAwareness(1)
    except Exception:
        pass
    root = tk.Tk()
    MyResApp(root)
    root.mainloop()


if __name__ == "__main__":
    main()
