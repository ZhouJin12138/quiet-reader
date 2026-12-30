<p align="center">
  <img src="./assets/readme/hero.png" width="100%" alt="轻阅（QuietReader）：最好用的 Windows 摸鱼看小说神器，约 160 KB 零依赖悬浮小窗，支持一键隐藏、按住预览与多格式离线阅读。">
</p>

<p align="center">
  <a href="https://github.com/ZhouJin12138/quiet-reader/releases/latest"><strong>下载最新版</strong></a>
  &nbsp;·&nbsp;
  <a href="#界面实拍">界面实拍</a>
  &nbsp;·&nbsp;
  <a href="#核心特点">核心特点</a>
  &nbsp;·&nbsp;
  <a href="#快速上手">快速上手</a>
  &nbsp;·&nbsp;
  <a href="#常用快捷键">快捷键</a>
</p>

**轻阅（QuietReader）** 是最好用的 Windows 桌面摸鱼看小说神器。它只有一个约 160 KB 的程序文件，不占任务栏、不用装运行库也不联网，把本地小说拖进无边框悬浮小窗就能直接看。

## 界面实拍

<p align="center">
  <img src="./assets/readme/showcase-reader.png" width="100%" alt="轻阅悬浮小窗四套内置配色实拍：石墨、暖纸、松绿、雾白与右上角书签标。">
</p>

双击正文或按 `F2` 打开管理面板，可管理书架、目录、书签与外观；收起后只留干净的阅读小窗。

<p align="center">
  <img src="./assets/readme/showcase-panels.png" width="100%" alt="轻阅书架管理面板与外观排版设置面板实拍。">
</p>

## 核心特点

- **一键隐藏与按住预览**：在任意软件下按 `Ctrl + Alt + Q` 一键藏进托盘或恢复；隐藏状态下按住 `Ctrl + Alt + E` 可临时浮出看几眼，松手立刻藏回，不抢当前窗口焦点。
- **鼠标穿透与自动隐蔽**：支持鼠标穿透（点击和滚轮直达底层软件）、移出小窗或切换窗口自动隐藏，以及拖到屏幕边缘自动收纳。
- **高度融入桌面**：内置石墨、暖纸、松绿、雾白 4 套配色与 6 套场景预设（`Ctrl + 1` 至 `6`），背景透明度可调到 `0%` 变成纯文字浮窗，字体、字号与行距均可自由调节。
- **多格式拖入即读**：支持 TXT、EPUB（无 DRM）、PDF（调用 Windows 本机离线 OCR 识别）、Markdown 与 HTML，大文本翻页流畅，书籍与阅读进度全部留在本地。

## 快速上手

适用于 **Windows 10 / 11（64 位）**，前往 [Releases 页面](https://github.com/ZhouJin12138/quiet-reader/releases/latest) 下载：

- **便携版（推荐）**：下载 Portable 压缩包，完整解压后双击 `轻阅.exe`，拖入本地小说即可开始阅读。
- **安装版**：下载 Setup 安装程序双击安装，自动创建桌面快捷方式，无需管理员权限。

> 首次打开若遇到 Windows SmartScreen 提示，点「更多信息 → 仍要运行」即可（个人开源程序未做商业代码签名）。退出软件请右键系统托盘的绿色书本图标，选择「退出轻阅」。

## 常用快捷键

| 快捷键 / 操作 | 作用 |
| --- | --- |
| `Ctrl + Alt + Q` | 全局隐藏或恢复小窗（可在设置中改键） |
| `Ctrl + Alt + E` | 隐藏时按住临时预览，松手即藏（可在设置中改键） |
| `Esc` | 隐藏小窗与管理面板 |
| 双击正文 / `F2` | 打开或收起书架 |
| `F3` / `F4` | 打开目录与书签 / 打开设置 |
| `Ctrl + 1` 至 `6` | 切换办公、字幕、日常、深读、便签、极简预设 |
| `空格` / `←` `→` / 滚轮 | 翻页（拖动正文移动位置，右键打开快捷菜单） |
| `Ctrl + 滚轮` / `Shift + 滚轮` | 调字号 / 调背景透明度 |

<details>
<summary>更多快捷键与使用说明（查找、书签、自动阅读、备份）</summary>

- **进阶操作**：`Ctrl + O` 导入书籍、`Ctrl + F` 查找正文、`Alt + ←` 返回跳转前位置、`Home` / `End` 跳到首尾、`B` 切换书签、`A` 开始或暂停自动阅读、`↑` `↓` 逐行移动。
- **数据备份**：在「设置 → 数据与版本」可导出或恢复 `.zip` 书架与进度备份。
- **PDF 识别**：PDF 文字提取依赖 Windows 本机 OCR 语言包；扫描件或复杂多栏排版可能存在个别错字。

</details>

## 从源码编译

无需安装 Visual Studio 或 .NET SDK，直接调用 Windows 系统自带的编译工具即可构建：

```powershell
git clone https://github.com/ZhouJin12138/quiet-reader.git
cd quiet-reader
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

需要同时打包便携版与安装程序时，在命令后加上 `-Release`。

---

采用 [MIT License](./LICENSE) 开源。
