<div align="center">

<img src="docs/brand/ultra-pro2-logo.png" width="120" alt="PCL Ultra logo" />

[![Organization](https://img.shields.io/badge/org-HUIJUI--NEXT-2ea44f?logo=github&logoColor=white)](https://github.com/HUIJUI-NEXT)
[![Sponsor](https://img.shields.io/badge/sponsor-%E8%B5%9E%E5%8A%A9%E4%BD%9C%E8%80%85-e85d75?logo=githubsponsors&logoColor=white)](https://huijui123neo.github.io/donate-site/)

[![Telegram](https://img.shields.io/badge/Telegram-Group-26A5E4?logo=telegram&logoColor=white)](https://t.me/Huijui123)
[![Telegram](https://img.shields.io/badge/Telegram-Channel-26A5E4?logo=telegram&logoColor=white)](https://t.me/HuiJuiSU)
[![QQ](https://img.shields.io/badge/QQ%20Group-Join-12B7F5?logo=tencentqq&logoColor=white)](https://qm.qq.com/q/iEtfx0tE9W)
[![License](https://img.shields.io/badge/license-PCL%20Distribution%20License-orange)](LICENCE)
[![Release](https://img.shields.io/github/v/release/HUIJUI-NEXT/PCL-Ultra?label=release&color=blue)](../../releases)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)](#系统要求)
[![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)](#系统要求)
[![VB.NET](https://img.shields.io/badge/VB.NET-WPF-512BD4?logo=visualstudio&logoColor=white)](https://learn.microsoft.com/dotnet/visual-basic/)

# PCL Ultra 2 Pro

**能看见壁纸的 Minecraft 启动器。**

玻璃工作区 · 60 帧动态壁纸 · 内置 EasyTier 联机 · LittleSkin 第三方登录 —— 基于 PCL 2.14 官方源码重编译并深度改造。

**当前版本 2.1.10** · [改造清单](docs/RELEASE-2.1.10.md) · [使用说明](docs/QUICKSTART-2-PRO.md) · [验证记录](docs/VALIDATION-2.1.10.md)

[简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [繁體中文](README.zh-TW.md) · [Русский](README.ru.md)

</div>

![PCL Ultra 2 Pro 玻璃工作区](docs/screenshots/pro2-219/home-graphite.png)

> 截图来自编译后的真实 WPF 窗口，使用本地隔离的测试数据；不代表已完成真实账号登录或游戏启动验收。

## 这一版想解决什么

大多数启动器把功能堆满之后，界面就成了「灰色背景 + 不透明卡片 + 一排按钮」。PCL Ultra 2 Pro 先把**材质**做对，再谈功能：

- **真的透**：卡片、侧栏、顶栏、旧页面共用一套玻璃语义，卡片透明度只压背景，不压正文；把顶栏拉到 0%，页面就真的完全透明。
- **真的顺**：滚动页内按钮点击不再被焦点重评估吞掉，版本卡片点标题就能展开，页面切换有动效且尊重「减少动画」。
- **真的能用**：内置 EasyTier 核心，开箱即可组虚拟局域网；账号除正版/离线外支持 LittleSkin 等 Authlib 服务；头像可以直接用角色皮肤，也可以把图片拖进窗口。
- **真的抗造**：53 组运行时回归、数千条断言，构建脚本一条命令跑完编译、测试与便携包打包。

| 外观工作室 · 玻璃与动效 | 工具工作台 · 联机与维护 |
|---|---|
| ![外观工作室](docs/screenshots/pro2-219/appearance-studio-frost.png) | ![工具工作台](docs/screenshots/pro2-219/workspace-tools.png) |

| 发现社区资源 | 轻色玻璃工作区 |
|---|---|
| ![发现页](docs/screenshots/pro2-219/discover-graphite.png) | ![浅色首页](docs/screenshots/pro2-219/home-frost.png) |

## 核心特性

### 玻璃材质工作区

- 冰川 / 暖瓷 / 石墨 / 自定义四套材质，三档密度，160 套强调配色，120 种入场动效组合。
- 卡片、侧栏、顶栏、旧页面控件共享同一套表面语义；玻璃层只改背景不透明度，正文与图标永远 100% 不透明。
- 页面薄雾与顶栏透明度联动：顶栏多透，内容区就多透，不再有一层永远擦不掉的白色画布。
- 圆角、描边、阴影、卡片透明度全部可调，自动保存并可导入/导出外观方案。

### 动态壁纸

- PNG / JPG / GIF / MP4 全支持，静态图与首帧交叉淡入。
- GIF 以 60 帧节拍调度、按帧延迟推进；静态图按原始分辨率解码，不缩到 2560 上限。
- 切页不暂停、最小化暂停、可选「非激活时暂停」「游戏中暂停」「电池供电暂停」，减少动画时自动停止装饰动效。

### 账号与头像

- 正版 / 离线 / 第三方（LittleSkin、任意 Authlib Injector 服务）三种登录方式。
- 第三方地址可在登录页直接切换，LittleSkin 一键填入；也支持拖入 `authlib-injector:yggdrasil-server:` 链接。
- 每个账号独立本地头像：选择图片、裁剪、缩放、旋转、还原，或一键使用当前角色皮肤；支持把图片直接拖进编辑器。

### 联机房间（EasyTier 内置）

- 工具工作台 → 联机房间，核心已随程序集打包，首次打开自动解压到 `PCL\EasyTier`，不需要单独下载。
- 填网络名称/密码即可加入同一个虚拟局域网，主机开局域网世界后把虚拟 IP 发给朋友即可。
- 支持自定义共享节点、DHCP 或固定网段、监听端口、主机名；窗口内实时显示日志与检测到的虚拟 IP，可一键复制联机说明。

> EasyTier 创建虚拟网卡需要管理员权限，首次启动可能触发系统授权提示；本机尚未完成真实组网验收。

### 效率与手感

- `Ctrl+K` 命令面板检索 36 个实际入口，支持多词过滤、最近使用与键盘导航。
- `Ctrl+1..7` 切换工作区，`Ctrl+,` 打开设置，`Esc` 关闭浮层。
- 窗口位置与大小记忆，多显示器可用；异常离屏时自动回中，并提供「重置窗口位置」命令。
- 可选跟随系统深浅色（浅色冰川 / 深色石墨），自定义材质不会被覆盖。

## 下载与运行

1. 前往 [Releases](../../releases) 下载 `PCL-Ultra-2-Pro-2.1.10.0-Release-*.zip`。
2. **解压到任意可写目录**后再运行 `PCL Ultra.exe`；直接在压缩包里双击会触发 PCL 的「需要解压」提示。
3. 首次启动会在程序目录生成 `PCL` 数据文件夹，EasyTier 核心在首次打开联机房间时解压。

便携包内附带 `改造清单.md`、`验证范围.md`、`SHA256SUMS.txt`、字体许可与 EasyTier 许可说明。

## 系统要求

| 项目 | 要求 |
|---|---|
| 系统 | Windows 10 1809+ / Windows 11（x64） |
| 运行时 | .NET Framework 4.8（Win10/11 自带） |
| 构建 | Visual Studio 2022/2026（.NET 桌面开发）+ .NET SDK + PowerShell 7 |

## 从源码构建

```powershell
# 还原、编译、跑完全部回归、打包便携包
pwsh -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Configuration Release

# 只编译并打包（跳过回归）
pwsh -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Configuration Release -SkipTests `
  -OutputDirectory "D:\build\pcl-ultra"

# 调试构建
pwsh -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Configuration Debug
```

- 产物在 `artifacts/`，包含运行依赖、许可、`SHA256SUMS.txt` 与验证文档。
- 源码构建首次需要运行字体获取脚本（只从 MiSans 官方 HTTPS 来源获取原始字体与许可 PDF）：`python tools/fetch-misans-fonts.py`。
- 构建前请先关闭正在运行的 `PCL Ultra.exe`，否则 MSBuild 会因可执行文件被占用而失败。
- 回归测试位于 `tests/`，覆盖控件、页面、材质、壁纸、输入、联机配置、头像与命令面板；单跑某个测试：`powershell -STA -File tests\page-layout.ps1 -Root <仓库根目录>`。

## 项目结构

```
├─ Plain Craft Launcher 2/      # 主工程（VB.NET / WPF）
│  ├─ Controls/                 # 自定义控件（MyCard、MyButton、MyScrollViewer、MyDropShadow…）
│  ├─ Modules/Ultra/            # 外观、壁纸、动效、诊断、更新等服务
│  ├─ Modules/Pro/              # 工作区、命令面板、工作室、头像、联机房间
│  ├─ Pages/                    # 页面（启动、游戏库、发现、工具、设置…）
│  └─ Resources/EasyTier/       # 内置 EasyTier 核心压缩包
├─ PCLCS/                       # C# 辅助库
├─ MeloongCore/                 # 上游公共库
├─ tests/                       # 53 组运行时回归
├─ docs/                        # 改造清单、验证记录、使用说明、截图
└─ build.ps1                    # 编译 / 测试 / 打包一键脚本
```

## 文档

| 文档 | 内容 |
|---|---|
| [快速上手](docs/QUICKSTART-2-PRO.md) | 首次启动、工作区、快捷键、外观与联机 |
| [2.1.10 改造清单](docs/RELEASE-2.1.10.md) | 玻璃校准、页面薄雾、搜索卡片重叠修复 |
| [2.1.10 验证记录](docs/VALIDATION-2.1.10.md) | 构建命令、53 组回归结果、主程序哈希、未验证项 |
| [性能与字体修复](docs/PERFORMANCE-AND-FONT-FIX.md) | 渲染、动效与实测数据 |
| [上游设计复盘](docs/UPSTREAM-PCL-DESIGN-REVIEW.md) | 与 PCL 原版的设计差异与取舍 |

## 已知限制

- 真实 LittleSkin 登录、真实 EasyTier 组网、真实 Minecraft 启动尚未在本机完成端到端验收。
- 微软登录需自备 Client ID，CurseForge 需自备 API Key（上游开源构建的固有限制）。
- 玻璃是应用内透明与层次效果，不是桌面背景实时模糊；极低透明度下文字会直接压在壁纸上，建议顶栏 ≥30%。
- 启动器 UI 以简体中文为主；英/日/繁/俄 README 为历史翻译，最新内容以中文 README 为准。
- 自动回归覆盖核心状态与页面构造，不等于所有账号服务、网络环境与高 DPI 组合均已验证。

## 赞助

PCL Ultra 的下载、构建与文档都由个人维护。如果它帮你省下了折腾启动器的时间，可以通过赞助页请作者喝杯咖啡：

- 赞助页：<https://huijui123neo.github.io/donate-site/>
- 启动器内：**工具工作台 → 诊断与更新 → 赞助作者**，或按 `Ctrl+K` 搜索「赞助」

赞助完全自愿，不解锁功能、不影响更新；所有功能对所有用户一致。

## 社区与反馈

| 渠道 | 入口 |
|---|---|
| Telegram 群组 | https://t.me/Huijui123 |
| Telegram 频道 | https://t.me/HuiJuiSU |
| QQ 群（内测反馈） | https://qm.qq.com/q/iEtfx0tE9W |
| GitHub Issues | [提交问题](../../issues) · [功能建议](../../issues/new) |

## 项目团队

| 角色 | 成员 |
|---|---|
| 作者 / 项目负责人 | [Huijui12325](https://github.com/Huijui12325) |
| 副作者 / 联合维护者 | [Yuyan9178345](https://github.com/Yuyan9178345) |
| 所属组织 | [HUIJUI-NEXT](https://github.com/HUIJUI-NEXT) |
| 上游 | [Meloong-Git/PCL](https://github.com/Meloong-Git/PCL) |

## 来源与授权

- 上游：[Meloong-Git/PCL](https://github.com/Meloong-Git/PCL)（含 [LICENCE](LICENCE)）与 [MeloongCore](https://github.com/Meloong-Git/MeloongCore)。
- 内置联机核心：[EasyTier](https://github.com/EasyTier/EasyTier) v2.6.4，Apache-2.0；随包附带 `LICENSE-NOTICE.txt` 与 wintun 版权说明。
- 默认正文字体 MiSans，按小米官方许可在软件内嵌使用；许可说明、官方 PDF、原始文件 SHA256 与来源随包提供。MiSans 不属于 OFL，不能单独分发字体副本；源码构建通过 `tools/fetch-misans-fonts.py` 从官方来源获取。
- 图标字体：`Segoe Fluent Icons` / `Segoe MDL2 Assets`（Windows 系统字体）。
- 本项目遵循上游 PCL 分发许可；PCL 版权归原开发者所有。
