# 字体、渲染与动效修复记录

日期：2026-11-20。PCL Ultra 2 Pro本地修复构建，未推送或发布Release。

## 2.1.1追加

当前新安装默认更纱黑体UI SC原三字重，已有有效字体选择保留，不再按旧schema将明确embedded转为system。新增实际密度、独立弹层阴影与懒加载生命周期修复，原始OFL许可/来源哈希随包分发，见[POLISH-2.1.1.md](POLISH-2.1.1.md)。以下为2.1.0当时的修复与测量记录。

## 2.1.0具体改动

- 默认正文改为系统UI字体：优先Segoe UI Variable Text，回退Segoe UI；中文使用Microsoft YaHei UI。不复制或分发Windows字体文件。
- 实际GlyphRun验证了中文MSYH/MSYHBD与Latin SEGUIVAR/Segoe字形文件，默认路径不依赖模拟加粗。内嵌Noto继续作为可选项，资源使用明确pack BaseUri并缓存，修复来回切换后意外fallback。
- 外观Schema升为3。读取Schema0/1/2旧默认embedded时在内存迁移到system；读取本身不改用户文件；Schema3或方案导入的明确embedded选择保留。
- 主窗口采用不透明原生HWND，Window.Opacity保持1，取消整窗旋转、缩放和alpha入退场。文字采用Auto，让WPF按实际表面条件选择文字渲染方式；不强迫所有透明叠层ClearType。
- Win11请求DWM原生圆角，旧系统保留矩形窗口降级；不靠逐像素透明或锯齿region裁切模拟外框。八方向缩放手柄保留，右/下预留13px操作带保护滚动条首尾。
- 原“不透明度”设置改为“材质浓度”，仅影响顶栏/壁纸覆盖表面，不降低文字和整个HWND的不透明度。
- 动画引擎有任务时跟随CompositionTarget.Rendering，无可见渲染时用低频fallback推进延迟回调；空闲取消Rendering订阅并停止timer。取消永久1ms AboveNormal轮询线程。
- 滚动每容器一个命名组，累计目标并重定向；外部拖动、减少动画、尺寸变化和卸载可以接管/结束，不叠加多个300ms增量组。
- 单个预设最多一个变换，纯淡入不分配变换。页入场仅动画视口内最多8项，间隔封顶；左页不再整页回弹缩放，列表项保留自己的按压缩放所有权。
- 修复旧组回调中取消/替换自身后，剩余旧动作仍执行的问题；列表项保留外部transform所有权，避免平移/Scale硬转异常。

## 实测证据与边界

### 独立窗口ABBA探针

同1180×760、同内容、同背景、同动画，只改变AllowsTransparency。当前机器为144Hz桌面、Arc A770，WPF能力Tier2：

| 顺序 | 窗口 | Rendering回调/秒 | p95间隔 |
|---|---|---:|---:|
| A1 | Layered | 72.30 | 13.893ms |
| B1 | Opaque | 143.36 | 6.946ms |
| B2 | Opaque | 143.30 | 6.946ms |
| A2 | Layered | 72.10 | 13.893ms |

此处只证明该探针在本机的合成调度差异，不是实际GPU present FPS，不代表所有设备都翻倍，也不能把layered直接等同软件渲染。

### 同一脚本的滚动/预设前后对测

每场600次滚轮事件、1440次预设播放，隔离真实WPF窗口。before/after使用相同harness SHA256，旧/新二进制分别冻结保存；Opaque/Layered各自前后比较，不跨模式归因。

| 指标 | Opaque前→后 | Layered前→后 |
|---|---:|---:|
| 匿名动画组峰值 | 38→0 | 41→0 |
| 总组峰值（含计数探针） | 39→2 | 42→2 |
| 滚轮Rendering p95 | 13.986→13.986ms | 13.986→13.986ms |
| 滚轮CPU时间 | 2187.5→1968.75ms | 1562.5→2109.375ms |
| Dispatcher完成操作 | 7676→2816 | 2428→1719 |

可以确认消除堆组、空闲轮询和额外调度。**活动期CPU没有一致改善，滚动回调p95没有提升，不能宣称全局帧率已提高。** 单次配对有调度噪声，短时句柄稳定也不能证明长期无泄漏。原始失败尝试保留，没有通过放松断言来隐藏。

### 原生窗口与字体验证

真实HWND验证无WS_EX_LAYERED、Opacity1、PMv2、DWM偏好读回、尺寸变化、按钮命中、最小化/还原；源八方向手柄与滚动条端点命中分别验证。当前机器PrintWindow字形对照里，Auto标题出现1243个彩色边缘像素，Grayscale为0；该诊断不是跨机器硬断言，也不能由截图证明物理显示圆角/实际FPS。

## 回归与复现

- font-typography.ps1：实际GlyphRun、字号/字重、来回切换、缓存、Schema迁移、编辑器Loaded与重启保存。
- page-transitions.ps1：真实开动画窗口，视口/数量上限、快速进退、减少动画、卸载、Scale与外部owner。
- pro-motion-engine.ps1：39项调度/滚动/取消/替换/所有权边界检查。
- pro-native-window.ps1 -UseBuiltAssembly：原生窗口与八方向/滚动条命中。
- pro-motion-performance.ps1：可指定旧/新BinDirectory，保存真实Rendering间隔、CPU、操作数和失败信息；不计入常规快速构建以免性能测量被其他测试污染。
- pro-render-diagnostics.ps1 -RunProbe -ABOnly：framework-only等内容ABBA；可另做SoftwareOnly对照，不修改进程外渲染策略或用户配置。

正常账号登录、游戏启动、正常MP4播放和所有显示器/驱动组合仍未完成端到端验收。
