<p align="center">
  <img src="./assets/readme/hero.png" width="100%" alt="轻阅 4.0（QuietReader）：160 KB 零依赖单文件 Windows 桌面悬浮阅读器，支持全局显隐、按住穿透预览与多格式离线导入。">
</p>

<p align="center">
  <a href="https://github.com/ZhouJin12138/quiet-reader/releases/latest"><strong>下载 v4.0 成品包</strong></a>
  &nbsp;·&nbsp;
  <a href="#界面实拍">界面实拍</a>
  &nbsp;·&nbsp;
  <a href="#01-隐蔽与预设">隐蔽与预设</a>
  &nbsp;·&nbsp;
  <a href="#02-离线导入与书架">离线导入与书架</a>
  &nbsp;·&nbsp;
  <a href="#03-快速上手与快捷键">快速上手</a>
  &nbsp;·&nbsp;
  <a href="#04-从源码编译">源码编译</a>
</p>

**轻阅（QuietReader）** 是一个只有约 160 KB 的 Windows 桌面悬浮阅读器，无需安装额外运行库，也不联网。它以无边框小窗浮在桌面任意位置，不占任务栏；需要时按一键整窗藏进托盘，或者按住预览键浮出来看几眼、松手即藏。

把本地的 TXT、EPUB、PDF、Markdown 或 HTML 拖进小窗就能直接读，所有书籍、封面与阅读进度都留在本地目录里。

<a id="界面实拍"></a>

<p align="center">
  <img src="./assets/readme/showcase-reader.png" width="100%" alt="轻阅 4.0 悬浮小窗四套内置配色实拍：石墨、暖纸、松绿、雾白与右上角书签标。">
</p>

双击正文或按 `F2` 唤出管理面板，可以管理书架、目录、书签、外观与快捷键；收起面板后只留干净的阅读小窗。

<p align="center">
  <img src="./assets/readme/showcase-panels.png" width="100%" alt="轻阅 4.0 书架管理面板与外观排版设置面板实拍。">
</p>

<a id="01-隐蔽与预设"></a>

<p align="center">
  <img src="./assets/readme/section-01-stealth.svg" width="100%" alt="01 藏得住的悬浮窗，一键切回专注">
</p>

轻阅把日常桌面阅读最怕的两件事——挡住工作窗口、来不及收起——做成了可组合的快捷开关：

<p align="center">
  <img src="./assets/readme/stealth-flow.svg" width="100%" alt="轻阅 4.0 隐蔽状态流转：悬浮小窗阅读、Ctrl+Alt+Q 隐藏驻留托盘、按住 Ctrl+Alt+E 穿透临时预览，以及鼠标穿透与贴边收纳。">
</p>

- **全局显隐与临时预览**：任意软件内按 `Ctrl + Alt + Q` 一键隐蔽或恢复；隐藏状态下按住 `Ctrl + Alt + E` 会以鼠标穿透方式临时浮出，松手立刻隐藏，不抢当前窗口焦点。两组热键均可在设置中自定义。
- **鼠标穿透与自动收纳**：开启鼠标穿透后，点击和滚轮直接透传到底层窗口（右键托盘绿色书本图标可随时关闭或「恢复正常操作」）。另支持移出小窗隐藏、切窗自动隐藏、拖到屏幕边缘自动收纳（移回展开）、启动隐藏到托盘及多显示器位置记忆。

<p align="center">
  <img src="./assets/readme/presets.svg" width="100%" alt="轻阅 4.0 六种内置场景预设：办公、字幕、日常、深读、便签、极简。">
</p>

除了 `Ctrl + 1` 到 `6` 六套内置预设与自定义「我的预设」，你还可以选用本机任意字体，并细调字号（12–36）、行数（1–12）、窗宽（280–1400 px）、背景不透明度（0%–100%，调到 0% 即可纯文字浮窗）、文字不透明度（15%–100%）、行距、字间距、左右留白、首行缩进与智能标点断行。

<a id="02-离线导入与书架"></a>

<p align="center">
  <img src="./assets/readme/section-02-engine.svg" width="100%" alt="02 本地多格式导入，长文翻页不卡顿">
</p>

| 格式 | 导入方式与处理机制 | 大小上限 |
| --- | --- | --- |
| **TXT / Markdown** | 自动识别 UTF-8 与 GBK（CP936）；超过 2 MB 自动切换内存映射分块读取 | 64 MB |
| **EPUB** | 按书脊阅读顺序提取纯文本正文（需无 DRM 加密） | 64 MB |
| **HTML / HTM** | 清理脚本与样式标签，仅保留正文段落 | 64 MB |
| **PDF** | 调用 Windows 本地文字识别（OCR）离线提取，不上传文件 | 512 MB |

- **安全存放与书架管理**：支持一次多选或直接拖入文件夹（读取第一层），统一以纯文本副本存入本地 `Books` 目录，不改动原文件。书架支持搜索、分类与状态筛选（在架 / 收藏 / 未读 / 阅读中 / 已读完 / 归档 / 回收站）、自定义封面，删书先入回收站且保留原文件与进度。
- **目录、书签与自动阅读**：自动识别中文章节、`Chapter` 与 Markdown 标题；支持全文关键词搜索、`B` 键书签（当前行有书签时右上角亮起细书签条）、`Alt + ←` 回退跳转前位置，以及「按秒 / 按字数停顿 / 逐行 / 平滑滚动」四种自动阅读和有效时长统计。
- **原子保存与一键备份**：进度文件每次原子写入并保留上一份副本，损坏时自动回退恢复。换电脑前在「设置 → 数据与版本」导出 `.zip` 备份包，恢复前会自动先为现有资料留存快照。

<a id="03-快速上手与快捷键"></a>

<p align="center">
  <img src="./assets/readme/section-03-start.svg" width="100%" alt="03 下载即读，常用键位一表速查">
</p>

**运行环境**：Windows 10 / 11（64 位），无需安装 .NET SDK 或其他运行库。

- **便携版（推荐先试）**：在 [Releases 页面](https://github.com/ZhouJin12138/quiet-reader/releases/latest) 下载 `QuietReader-4.0-Portable.zip`，**完整解压**到可写的个人文件夹后双击 `轻阅.exe`。首次启动会自动生成《轻阅入门》，拖入本地书籍即可开始读。
- **独立安装版**：下载 `QuietReader-4.0-Setup.exe` 并双击，安装到当前用户目录（`%LOCALAPPDATA%\Programs\QuietReader`）并自动创建桌面快捷方式，无需管理员权限。已有便携版书架时，可在原程序按 `F4` →「数据与版本」→「安装到个人目录」一并迁移。

> **关于 Windows 安全提示**：成品包为个人开源编译的未签名程序，首次打开如遇 SmartScreen 提示「Windows 已保护你的电脑」，点击「更多信息」→「仍要运行」即可；也可直接按下一节命令在本机自行编译。

### 快捷键速查

| 快捷键 / 操作 | 作用 |
| --- | --- |
| `Ctrl + Alt + Q` | 全局隐藏或恢复小窗（可在设置中改键） |
| `Ctrl + Alt + E` | 小窗隐藏时按住临时预览，松手即藏（可在设置中改键） |
| `Esc` | 隐藏小窗与管理面板 |
| 双击正文 / `F2` | 打开或收起书架 |
| 右键正文 / 拖动正文 | 打开快捷菜单 / 移动小窗位置 |
| `F3` / `F4` | 打开目录与书签 / 打开阅读设置 |
| `Ctrl + 1` 至 `6` | 切换办公、字幕、日常、深读、便签、极简预设 |
| `空格` / `←` `→` / `PgUp` `PgDn` | 翻页 |
| `↑` `↓` / 鼠标滚轮 | 逐行移动 / 翻页（可在设置中改为逐行滚轮） |
| `Ctrl + 滚轮` / `Shift + 滚轮` | 调字号 / 调背景不透明度 |
| `Ctrl + O` / `Ctrl + F` | 导入书籍 / 查找正文关键词 |
| `Alt + ←` / `Home` `End` | 返回跳转前位置 / 跳到开头与结尾 |
| `B` / `A` | 切换当前行书签 / 开始或暂停自动阅读 |

<a id="04-从源码编译"></a>

<p align="center">
  <img src="./assets/readme/section-04-build.svg" width="100%" alt="04 零额外依赖编译，与使用边界说明">
</p>

无需 Visual Studio 或 .NET SDK，直接调用 Windows 10 / 11 系统自带的 .NET Framework 64 位编译器与 `WinMetadata`，几秒即可完成隔离编译与全项自检：

```powershell
# 克隆仓库
git clone https://github.com/ZhouJin12138/quiet-reader.git
cd quiet-reader

# 编译并运行自动化自检，输出 dist\轻阅.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 编译、自检并同步打包便携压缩包与独立安装程序（输出到 dist\release\）
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Release
```

<details>
<summary>查看项目目录结构（7 个纯 C# 源码模块）</summary>

```text
quiet-reader/
├── build.ps1              # 零额外依赖构建、自检与发行打包脚本
├── 说明.txt               # 随便携包附带的纯文本使用说明
├── assets/
│   ├── QuietReader.ico    # 应用与托盘图标
│   └── readme/            # README 混合首图、实拍板、章节横幅及 source/ 源图层
└── src/
    ├── QuietReader.cs     # 主悬浮窗、书架/面板框架、托盘与状态保存
    ├── Reader.cs          # 排版断行、按住预览、鼠标穿透、贴边收纳与自动阅读
    ├── Formats.cs         # TXT/MD/EPUB/HTML/PDF OCR 导入与大文本内存映射引擎
    ├── Library.cs         # 书架筛选/排序/封面、章节解析、正文搜索与统计
    ├── Preferences.cs     # 场景预设、外观实时预览、全局快捷键与隐藏选项
    ├── Tools.cs           # 备份导出恢复、独立安装迁移、卸载与开机自启
    └── Verification.cs    # 隔离环境自检套件与单实例入口
```

</details>

### 使用边界

- **PDF 识别依赖本机语言包**：建议先在 Windows「设置 → 时间和语言 → 语言和区域」确认已安装对应语言组件；扫描件或复杂多栏排版可能出现错字或顺序差异。
- **EPUB 与离线原则**：仅支持无加密 EPUB；软件不含联网统计、云同步或自动更新。书架里的「在线书库」仅在浏览器中打开 Project Gutenberg 中文公版书目录。
- **退出与卸载**：退出请右键托盘绿色书本图标选择「退出轻阅」。独立安装版可在设置或 Windows 应用管理中卸载，默认保留个人书籍与进度。

---

本项目采用 [MIT License](./LICENSE) 开源。
