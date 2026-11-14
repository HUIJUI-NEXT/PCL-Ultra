# PCL Ultra

> 基于 **PCL 2.14** 官方开源代码重新编译并深度改造的 Minecraft 启动器。
> 不是换皮，是把官方源码拉下来真·重编译，再在源码层动刀。

![顶栏玻璃 Dock · 滑块覆盖到哪里，哪一段文字才变色](docs/screenshots/dock-cover.png)

## 这是什么

PCL Ultra 是 [PCL](https://github.com/Meloong-Git/PCL)（Plain Craft Launcher）的一个深度定制分支：

- 保留原版全部功能（下载、启动、版本管理、Mod 管理……）
- 重做了顶栏导航：**玻璃 Dock**，可点击、可拖动、松手吸附
- 新增 **Ultra 面板**：主题、性能、代理、个性化背景、账号、网络体检、下载加速
- 全局视觉重制：卡片、列表、按钮、输入框、下拉框、滚动条
- 主题系统：默认蓝 / 冷青 / 暖橙 / 中性

## 截图

| 启动页 | 下载页 |
|---|---|
| ![启动页](docs/screenshots/launch.png) | ![下载页](docs/screenshots/download.png) |

| Ultra 面板 | 设置页 + Dock |
|---|---|
| ![Ultra 面板](docs/screenshots/ultra-panel.png) | ![设置页](docs/screenshots/dock-settings.png) |

## 核心特性

### 玻璃 Dock（顶栏导航）

- 顶栏内嵌一条半透明玻璃长条，圆角胶囊，带描边、顶部高光与冷色投影
- **玻璃滑块**：三层质感（渐变底 + 高光 + 细描边）
- **逐像素覆盖高亮**：滑块盖住哪一段文字/图标，哪一段才变深色——不是整项提前变色
- **点击切换**：点任意项切到对应页面
- **拖动跟手**：按住滑块左右拖动，滑块中心跟随鼠标
- **松手吸附**：松手吸附到最近项并切页；拖出 Dock 两端也有效，不会回弹
- **失败回退**：初始化全程 `Try`，任何一步失败自动退回原生导航，不闪退、不留白
- **页面同步**：通过返回键或其他方式切页时，滑块自动同步

### Ultra 面板

- 六边形战绩雷达 + 数据带
- 四路网络体检（Cloudflare / Modrinth / Mojang / BMCLAPI）
- 下载加速（线程 / 源 / 限速）
- 主题切换、启动器代理、账号、个性化背景
- 杂鱼语皮肤层（可逆、可持久化）

### 全局视觉

- 卡片：圆角 12、极淡纵向渐变、1px 描边、按父容器下标错峰淡入
- 列表行：行高 70、图标 54 圆角 10、内缩 hover 胶囊
- 按钮 / 输入 / 下拉 / 滚动条：圆角 7 / 6 / 8 / 4
- 动画令牌：六档时长 + 三套缓动

## 下载

前往 [Releases](../../releases) 下载 `PCL-Ultra-<版本>.zip`，解压后运行 `PCL Ultra.exe`。

> 运行需要 **.NET Framework 4.8**（Windows 10/11 自带）。

## 从源码构建

环境要求：

- Visual Studio 2022 / 2026（含「.NET 桌面开发」工作负载）
- .NET SDK（用于还原 PCLCS 依赖）

步骤：

```powershell
# 1. 还原 PCLCS 依赖
dotnet restore PCLCS\PCLCS.csproj

# 2. 用 MSBuild 编译主工程
msbuild "Plain Craft Launcher 2\Plain Craft Launcher 2.vbproj" -p:Configuration=Release

# 3. 产物
# "Plain Craft Launcher 2\bin\PCL Ultra.exe"
```

> `MeloongCore` 是子模块（见 `.gitmodules`），本仓库已包含其源码；若单独更新请克隆
> https://github.com/Meloong-Git/MeloongCore 。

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

## 已知限制

- 深色主题未提供（需重建语义色板）
- 逐页布局重排未全部完成
- 账号管理器为视图级，未做增删改与实例绑定
- 微软登录需自备 Client ID，CurseForge 需自备 API Key（上游开源构建的固有限制）
- 设置里的「功能隐藏」开关不会隐藏 Dock 项（默认关闭，不影响使用）

## 来源与授权

- 上游：[Meloong-Git/PCL](https://github.com/Meloong-Git/PCL)（含 LICENCE）
- 依赖：[Meloong-Git/MeloongCore](https://github.com/Meloong-Git/MeloongCore)
- 图标字体：`Segoe Fluent Icons` / `Segoe MDL2 Assets`（Windows 系统字体）
- 本分支维护：[HuiJui-forge](https://github.com/HuiJui-forge)

本项目遵循上游许可协议（见 [LICENCE](LICENCE)）。PCL 版权归原开发者所有。
