# PCL Ultra 2 Pro 2.1.7 改造清单

本轮专注“手感与稳定性”，修的是实机点不动的三类问题，而不是继续堆新功能。

## 修复

- **滚动页内按钮点击失效**：`MyButton` 在按下瞬间 `Focus()` 会触发 WPF 焦点重评估，焦点被祖先 `MyScrollViewer` 短暂夺走时旧逻辑立刻 `CancelPress()`，MouseUp 便直接返回。现在只有“没有按下鼠标”时才取消按压，滚动页里的「立即保存」「选择本地壁纸」「导入外观方案」「默认蓝/冷青/暖橙/中性」等按钮全部恢复。
- **版本卡片无法展开**：卡片标题 `MainTextBlock` 是 `IsHitTestVisible=False`，卡片根 Grid 又没有背景，于是标题行只有字形能命中，点空白处整张卡片像坏了。现在卡片根补透明背景，标题行任意位置都能展开/折叠。
- **页面切换无动画**：`UltraMotion.Enabled` 原来强制要求 Windows “在窗口内动画控件”开启，很多性能优化过的机器该项是关闭的，导致整页切换完全无动画。现在该开关只作为无障碍默认值参考，应用内「减少动画」才是唯一权威。
- **全部网络请求失败**：`User-Agent` 曾拼入 `Ultra 2 Pro · 2.1.6.50`，含空格与「·」，被 .NET 头解析器拒绝，Mojang / Modrinth / LittleSkin 全挂。改用 ASCII 版本令牌 `PCLUltra-<版本>`。
- **弹窗与旧控件实色**：`MyMsgText` / `MyMsgInput` / `MyMsgSelect` 去掉硬编码白底与灰字，改用主题画刷与 18px 圆角；服务地址输入换成 `MyTextBox`。
- **卡片玻璃质感**：有壁纸时 `CardSurfaceOpacity` 收敛到 0.42–0.70，卡片与弹窗随壁纸透出，不再是一块实色板。

## 体验

- 动态壁纸按 60 帧调度 GIF 帧，切页不再暂停（仍尊重最小化、失焦、省电、运行游戏、减少动画）。
- 壁纸按原分辨率解码，只对超过 4000 万像素的图片做等比缩放。
- 选择壁纸后自动把卡片/顶栏透明度调到能看见壁纸的区间。
- 联机房间：EasyTier 核心随包内置（`Resources/EasyTier/easytier-core.zip`），首次打开自动解压到启动器目录，无需手动下载；窗口控件全部换成 `MyButton` / `MyTextBox` / `MyCheckBox`。

## 已知边界

- 真实 LittleSkin 登录、真实 EasyTier 组网、真实 Minecraft 启动仍未在本机验收。
- 玻璃是应用内透明与层次效果，不是桌面级实时模糊。
- 100% / 125% 之外的 DPI 组合仍待验证。
