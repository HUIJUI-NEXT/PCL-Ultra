<div align="center">

<img src="docs/logo.png" width="120" alt="PCL Ultra logo" />

[![Organization](https://img.shields.io/badge/org-HuiJui--forge-2ea44f?logo=github&logoColor=white)](https://github.com/HuiJui-forge)
[![Telegram](https://img.shields.io/badge/Telegram-Group-26A5E4?logo=telegram&logoColor=white)](https://t.me/Huijui123)
[![Telegram](https://img.shields.io/badge/Telegram-Channel-26A5E4?logo=telegram&logoColor=white)](https://t.me/HuiJuiSU)
[![QQ](https://img.shields.io/badge/QQ%20Group-Join-12B7F5?logo=tencentqq&logoColor=white)](https://qm.qq.com/q/iEtfx0tE9W)
[![License](https://img.shields.io/badge/license-PCL%20Distribution%20License-orange)](LICENCE)
[![Release](https://img.shields.io/github/v/release/HuiJui-forge/PCL-Ultra?label=release&color=blue)](../../releases)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)](#系统要求)
[![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)](#系统要求)
[![VB.NET](https://img.shields.io/badge/VB.NET-WPF-512BD4?logo=visualstudio&logoColor=white)](https://learn.microsoft.com/dotnet/visual-basic/)
[![Docs](https://img.shields.io/badge/docs-5%20languages-8A2BE2)](#语言)
[![Last commit](https://img.shields.io/github/last-commit/HuiJui-forge/PCL-Ultra?label=last%20commit&color=green)](../../commits)

# PCL Ultra

**基于 PCL 2.14 官方开源代码重新编译并深度改造的 Minecraft 启动器**

不是换皮——源码重编译 + 源码级改造。

[简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [繁體中文](README.zh-TW.md) · [Русский](README.ru.md)

<a href="https://github.com/Meloong-Git/PCL">上游 PCL</a> · <a href="../../issues">反馈问题</a> · <a href="../../issues/new">功能建议</a> · <a href="../../releases">更新日志</a>

</div>

![1.1 导航控件渲染](docs/screenshots/v1.1/navigation.png)

**2.0.0** · [详细更新说明](docs/RELEASE-2.0.0.md) · [下载正式版](https://github.com/HuiJui-forge/PCL-Ultra/releases/tag/v2.0.0) · [使用说明](docs/QUICKSTART-2.0.md)

PNG/JPG/GIF/MP4壁纸、卡片/侧栏/顶栏材质、自动保存外观、160配色搜索、120动效组合、Modrinth批量模组匹配与下载、诊断摘要及模组哈希清单。功能边界和未完整验收项见[验证范围](docs/VALIDATION-2.0.md)。

## V2 界面

图片为真实WPF控件离屏渲染，不是完整桌面操作截图。

![动态壁纸与全局材质设置](docs/screenshots/v2/wallpaper-material.png)

| 批量模组下载 | 可预览诊断摘要 |
|---|---|
| ![批量下载](docs/screenshots/v2/batch-mods.png) | ![诊断](docs/screenshots/v2/diagnostics.png) |

---

## 这是什么

PCL Ultra 是 [PCL](https://github.com/Meloong-Git/PCL)（Plain Craft Launcher）的一个深度定制分支：

- **保留原版全部功能**：下载、启动、版本管理、Mod 管理、整合包、资源包、光影包……
- **重做顶栏导航**：玻璃 Dock，可点击、可拖动、松手吸附、逐像素覆盖高亮
- **新增 Ultra 面板**：主题、性能、代理、个性化背景、账号、网络体检、下载加速
- **全局视觉重制**：卡片、列表、按钮、输入框、下拉框、滚动条
- **外观工作室**：160 套全局浅色强调配色、120 个入场预设组合、减少动画选项
- **壁纸材质**：PNG/JPG/GIF/MP4，卡片/侧栏/顶栏透明度，描边/阴影/圆角，自动保存与方案分享
- **批量模组**：Modrinth精确匹配、required依赖预览、暂存哈希验证，不覆盖已有文件
- **字体**：内嵌 Noto Sans CJK SC或系统UI可选，许可随程序分发
- **更新服务**：启动及每 10 分钟查询正式 Release，支持稍后提醒和跳过版本；确认后打开官方发布页

## 1.1 基础控件图集（历史版本）

本节是新版真实WPF控件离屏渲染，使用编译资源；不是联网业务操作截图。

![外观工作室：160套配色与动效](docs/screenshots/v1.1/appearance-studio.png)

| 默认主页卡片 | 资源搜索布局 |
|---|---|
| ![主页](docs/screenshots/v1.1/home-card.png) | ![搜索](docs/screenshots/v1.1/resource-search.png) |

![150%字体渲染样张](docs/screenshots/v1.1/typography-150.png)

## 1.0 历史截图（不代表新版外观）

| 启动页 | 下载页 |
|---|---|
| ![启动页](docs/screenshots/screenshot-01-launch.png) | ![下载页](docs/screenshots/screenshot-02-download.png) |

| Ultra 面板 | 设置页 |
|---|---|
| ![Ultra 面板](docs/screenshots/screenshot-03-ultra.png) | ![设置页](docs/screenshots/screenshot-04-settings.png) |

| Dock 特写（停稳） | Dock 特写（拖动中 · 覆盖一半） |
|---|---|
| ![Dock 停稳](docs/screenshots/screenshot-05-dock.png) | ![Dock 覆盖](docs/screenshots/screenshot-06-dock-cover.png) |

## 核心特性

### 玻璃 Dock（顶栏导航）

| 能力 | 说明 |
|---|---|
| 玻璃胶囊 | 顶栏内嵌半透明玻璃长条，圆角胶囊，带描边、顶部高光与冷色投影 |
| 轻半透明滑块 | 双段浅色表面 + 细描边 + 轻阴影，不再叠加亮白高光条 |
| 逐像素覆盖高亮 | 滑块盖住哪一段文字/图标，哪一段才变深色；不是整项提前变色 |
| 点击切换 | 点任意项切到对应页面 |
| 拖动跟手 | 按住滑块左右拖动，滑块中心跟随鼠标 |
| 松手吸附 | 松手吸附到最近项并切页；拖出 Dock 两端也有效，不会回弹 |
| 失败回退 | 初始化全程 `Try`，任何一步失败自动退回原生导航，不闪退、不留白 |
| 页面同步 | 通过返回键或其他方式切页时，滑块自动同步 |

实现要点：每个导航项叠两层（白字 + 深色字），深色层用**滑块的矩形当裁剪蒙版**，
每帧跟随滑块位置更新；文字层压在滑块之上，所以覆盖区变深色、非覆盖区保持白字。

### Ultra 面板

- 六边形战绩雷达 + 数据带（版本 / 模组 / Java / 评分）
- 四路网络体检（Cloudflare / Modrinth / Mojang / BMCLAPI）
- 下载加速（线程 / 源 / 限速）
- 主题切换、启动器代理、账号、个性化背景
- 杂鱼语皮肤层（可逆、可持久化）

### 全局视觉

- 共用卡片：圆角 14、浅色渐变、1px 描边、主题强调条与柔和阴影。
- 列表悬停背景：圆角 9，保留不同业务列表的原有行高。
- 按钮圆角 9；输入、密码框和下拉弹层圆角 8。
- 120 个入场预设是 **12 种运动方式 × 10 档节奏**，接入共用页面入场和可见预览；支持减少动画。
- Dock 使用渐变、高光和阴影模拟玻璃，不是桌面背景实时模糊。
- [视觉覆盖与验证范围](docs/VISUAL-COVERAGE.md) · [重构记录](docs/REFACTOR-1.1.md)

## 系统要求

| 项目 | 要求 |
|---|---|
| 系统 | Windows 10 / 11（x64） |
| 运行时 | .NET Framework 4.8（Win10/11 自带） |
| 构建 | Visual Studio 2022/2026（.NET 桌面开发）+ .NET SDK |

## 下载

前往 [Releases](../../releases) 下载 `PCL-Ultra-<版本>.zip`，解压后运行 `PCL Ultra.exe`。

## 从源码构建

```powershell
# 还原、编译、运行回归测试、打包
./build.ps1 -Configuration Release

# 开发配置
./build.ps1 -Configuration Debug

# 产物在 artifacts/；每个包包含运行依赖、许可与 SHA256SUMS.txt
```

> 当前仓库直接包含 `MeloongCore` 源码，无需初始化子模块；上游来源为 https://github.com/Meloong-Git/MeloongCore 。

## 项目结构

```
├─ Plain Craft Launcher 2/     # 主工程（VB.NET / WPF）
│  ├─ Controls/                # 自定义控件（含 UltraDock.vb）
│  ├─ Pages/                   # 页面
│  ├─ Modules/                 # 模块（含 ModUltra*.vb）
│  └─ ...
├─ PCLCS/                      # C# 辅助库
├─ MeloongCore/                # 上游公共库
├─ patches/                    # 上游版本补丁
└─ docs/screenshots/           # 截图
```

## 技术说明

- **图标**：系统 `Segoe Fluent Icons`（回退 `Segoe MDL2 Assets`）矢量字形，不手写 Path。
- **关于 ModernWpf**：实测其 `SymbolIcon` 底层就是上面的系统图标字体；引入 7.5MB dll 并合并
  资源字典会接管全应用控件样式，风险大于收益。因此只取「系统图标字体 + Fluent 缓动曲线」，
  不引运行时依赖。
- **为什么容器自绘**：现有 UI 库都无法提供「48px 顶栏内嵌胶囊」形态——HandyControl 无分段控件，
  Wpf.Ui 要求 net6+，ModernWpf 的 NavigationView 是侧栏级。

## 已知限制

- 深色主题未提供（需重建语义色板）
- 逐页布局重排未全部完成
- 账号管理器为视图级，未做增删改与实例绑定
- 微软登录需自备 Client ID，CurseForge 需自备 API Key（上游开源构建的固有限制）
- 五种语言目前指说明文档；启动器 UI 仍以简体中文为主。
- 自动回归覆盖核心状态与页面构造，不等于所有账号服务、网络环境和高 DPI 布局均已验证。

## 社区与反馈

遇到问题、想尝鲜内测、或者只是想看作者发疯，都可以来这里：

| 渠道 | 入口 |
|---|---|
| Telegram 群组 | https://t.me/Huijui123 |
| Telegram 频道 | https://t.me/HuiJuiSU |
| QQ 群（内测反馈 213 班） | https://qm.qq.com/q/iEtfx0tE9W |
| GitHub Issues | [提交问题](../../issues) |

## 语言

- [简体中文](README.md)
- [English](README.en.md)
- [日本語](README.ja.md)
- [繁體中文](README.zh-TW.md)
- [Русский](README.ru.md)

## 项目团队

| 角色 | 成员 |
|---|---|
| 作者 / 项目负责人 | [Huijui12325](https://github.com/Huijui12325) |
| 副作者 / 联合维护者 | [Yuyan9178345](https://github.com/Yuyan9178345) |
| 所属组织 | [HuiJui-forge](https://github.com/HuiJui-forge) |

[团队职责说明](MAINTAINERS.md)。以上为 PCL Ultra 分支的团队角色；上游作者及许可声明保持不变。

## 来源与授权

- 上游：[Meloong-Git/PCL](https://github.com/Meloong-Git/PCL)（含 [LICENCE](LICENCE)）
- 依赖：[Meloong-Git/MeloongCore](https://github.com/Meloong-Git/MeloongCore)
- 图标字体：`Segoe Fluent Icons` / `Segoe MDL2 Assets`（Windows 系统字体）
- 本分支维护：[HuiJui-forge](https://github.com/HuiJui-forge)

本项目遵循上游许可协议（见 [LICENCE](LICENCE)）。PCL 版权归原开发者所有。
