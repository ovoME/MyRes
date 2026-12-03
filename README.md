# MyRes

Windows 快捷切换分辨率与缩放（DPI）的桌面小工具，支持一键注销、重启，并在同级目录保存 `MyRes.ini` 配置文件。

## 功能特性

- **自定义切换**：枚举当前显示器支持的分辨率与常用缩放比例（100% - 250%），一键应用。
- **快捷预设 (`MyRes.ini`)**：在 `MyRes.exe` 同级目录自动生成并读取 `MyRes.ini`，支持添加、删除、双击一键切换预设。
- **系统操作**：内置一键注销、一键重启（带二次确认），方便修改 DPI 缩放后快速生效。

## 自动升级与发布

项目已配置 GitHub Actions (`.github/workflows/release.yml`)：
- 以后每次更新代码后，只需在项目目录运行 `.\update_release.ps1`（可选指定版本号如 `.\update_release.ps1 v1.0.2`，不指定则自动递增补丁版本号）。
- 脚本会自动提交推送代码并打上新 Tag，GitHub Actions 会自动构建最新的 `MyRes.exe` 并发布到 GitHub Releases。
