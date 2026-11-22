# PCL Ultra 2 Pro 验证范围

日期：2026-11-20。产品数字版本2.1.2（程序2.1.2.0）。最终集成构建与测试的原始结果随交付包外的“构建与测试日志-2.1.2.txt”一并提供。

## 验证方式

- Visual Studio 18 MSBuild、.NET Framework 4.8，Release构建。
- 主要行为使用已构建程序集的WPF控件与页面运行时检查；另保留明确标注的源码几何单元测试和XAML静态契约检查。
- 弹层测试使用已构建类及从Application.xaml提取的资源字典；native窗口测试含FormMain源契约。这些不代表完整编译BAML或正常启动流程的端到端验收。
- 账号、库与任务使用隔离的测试配置/元数据；不登录、不上传皮肤、不安装到用户游戏目录。
- 完整壳层在860×600、1180×760下验证几何与命令入口，并以96/144/192 DPI离屏渲染。它不等于真实多显示器热插拔或所有驱动组合测试。
- 对照上游PCL 2.14.0.0固定提交，保留原生MyDropShadow绘制，实际采纳与不采纳项见UPSTREAM-PCL-DESIGN-REVIEW.md。

## 字体与流畅性追加验证

本轮增加真实GlyphRun字体检查、真实开动画页面、原生HWND/缩放手柄/滚动条端点验证，以及隔离前后性能测量。具体数据和限制见[PERFORMANCE-AND-FONT-FIX.md](PERFORMANCE-AND-FONT-FIX.md)。Rendering回调间隔不是present FPS，测量没有证明活动期CPU全面降低。

本轮再加入更纱UI原三字重、实际密度、弹层阴影与懒加载生命周期回归，具体说明见[POLISH-2.1.1.md](POLISH-2.1.1.md)。

本轮追加共用菜单/提示、输入键盘焦点、四页窄宽/短视口及共享懒加载几何回归，具体范围见[GLOBAL-POLISH-2.1.2.md](GLOBAL-POLISH-2.1.2.md)。

## 自动检查

| 范围 | 脚本/证据 |
|---|---|
| 首页、游戏库、搜索、筛选、排序、空状态、实际密度与窄宽布局 | pro-home-library.ps1、pro-workspace-round2.ps1、pro-density.ps1 |
| 输入、编辑下拉、原生下拉、弹层宽度、选中文字、验证、重套模板 | hex-shared-controls.ps1（文件名保留历史，当前断言圆角控件） |
| 四材质、密度、增强对比度、持久化、独立顶栏不透明度与卡片阴影 | pro-materials.ps1 |
| 外观工作室、主题刷新、圆角资源和编辑预览 | pro-studio.ps1 |
| 每账号头像、裁切、旋转、解码限制、损坏回退与身份捕获 | pro-avatar.ps1 |
| 任务状态、错误详情、重试、失败历史、关闭回收与发现页 | pro-task-discovery.ps1 |
| 32命令目录、搜索、最近操作、键盘关闭、原生弹层滚动条与独立阴影 | pro-command-center.ps1、pro-surface-polish.ps1 -UseBuiltAssembly |
| 懒加载的卸载、重挂、换父、回调异常与重入 | pro-lazy-load.ps1 |
| 共用控件键盘/禁用/卸载、单选分组、焦点、导航、切页 | pro-controls.ps1、pro-input-polish.ps1、dock-runtime.ps1、page-transitions.ps1 |
| 编译资源中的右键菜单、子菜单、复选/焦点/滚动、三材质与长提示 | pro-popup-polish.ps1 |
| 四页源视觉边界及真实BAML构造、名称/生成成员、离屏未加载检查 | pro-page-polish.ps1 -VerifyCompiledPages |
| 16个业务页面、对话框与共用资源 | page-layout.ps1、visual-resources.ps1 |
| 更新版本/发布筛选、协议/本地回环、持久化与JSON安全 | update-policy.ps1、pro-protocol.ps1、settings-persistence.ps1、core-runtime.ps1 |
| 模组匹配、依赖、版本、哈希、文件名和路径边界 | batch-mods.ps1 |
| 图片释放文件锁、GIF解码/合成、壁纸窗口暂停恢复 | wallpaper-decode.ps1、gif-composition.ps1、wallpaper-runtime.ps1 |
| 渐变笔刷动画兼容、媒体失败恢复、20次资源回收、外观编辑保存 | media-host-test.ps1 |

各脚本会检查重叠条件，不把断言相加为独立功能数或“完整覆盖率”。独立UltraHexSurface的几何测试仍保留供历史/品牌控件兼容使用，普通卡片已不使用六边形。

## 截图说明

图片来自本次编译的真实WPF窗口/页面和明确的测试文案，不是网页概念图；不代表用户已登录或游戏已运行。吉祥物来自用户提供的原图，派生资产保留人物、猫和圆环；来源与透明处理审计见docs/brand。

## 尚未验收的端到端场景

- 真实微软/第三方账号登录与Minecraft游戏启动。
- 实际安装到用户游戏目录、全部公共服务/网络环境与代理组合。
- 正常MP4文件的实际播放；没有提供本地样本，当前覆盖GIF与非法MP4的回退路径。
- 所有设备、显示缩放、辅助技术、显卡和多显示器组合。
- 外部动态XAML、第三方主页内容和扩展资源的完整主题适配。

本轮没有推送Git、发布Release、删除游戏文件或迁移用户账号配置。
