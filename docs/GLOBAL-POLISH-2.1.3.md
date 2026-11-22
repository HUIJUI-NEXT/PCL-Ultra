# PCL Ultra 2 Pro · 2.1.3 全局打磨

本轮将 MiSans 接入为新安装默认字体，并完成无窗口字体、BAML 与资源完整性回归。已有 `system`、`embedded`、`sarasa-ui` 偏好继续保留，外观 Schema 仍为 3；缺少或无效字体键才回退到 MiSans。

MiSans 使用小米官方原始静态 TTF，未安装到系统、未改名、未子集化、未修改字形。官方 PDF 许可随便携包提供，软件 About 页面明确注明 MiSans。MiSans 是小米定制许可字体，不是 SIL OFL；源码不直接分发裸 TTF，首次源码构建通过 `tools/fetch-misans-fonts.py` 从官方 HTTPS 包获取并校验 CRC、SHA256、SFNT 元数据及许可 PDF 哈希。

文字覆盖范围包括全局 `TextBlock`、`MyTextBox`、`PasswordBox`、`ComboBox`、原生 `TextBox` 搜索控件、命令面板输入框和两个页面占位文字。正文使用 Display 排版、Auto 渲染、布局取整和像素对齐；没有强制 Aliased、软件渲染或修改系统 ClearType。

主窗口 `PanForm`、导航文字和常用原生输入控件恢复 `UseLayoutRounding=True` 与 `SnapsToDevicePixels=True`。普通图片保持 HighQuality 缩放，Minecraft 像素资源仍使用其专用像素策略。按压动画不改变控件外部尺寸，动效引擎继续在空闲时停止时钟。

## 验证

- `tests/misans-typography.ps1`：11 个独立进程阶段、414 项检查，覆盖默认值、配置迁移、编辑器、四种字体读写、真实 GlyphRun、程序包 TTF SHA256 与无窗口断言。
- 扩展隔离回归另覆盖主页/游戏库、工作台、任务与版本发现、命令面板、材质持久化、头像、回环协议、共享圆角控件、旧多边形表面几何和更新策略；合计 1,428 项离屏/无窗口断言通过。跨进程设置、PNG/JPEG/GIF 解码和批量模组文件保护测试也通过。
- `tests/pro-render-quality-source.ps1`：XML 检查主表面和导航文字的像素对齐属性。
- Release MSBuild：`2.1.3.0`，BAML 编译通过，便携包包含 MiSans 许可说明、来源 JSON、官方许可 PDF 和 SHA256SUMS。

这些结果验证的是本机 96 DPI 的 WPF 源码与隔离渲染路径，不等同于所有显卡、缩放比例、真实账号登录或 Minecraft 启动流程的端到端验收。
