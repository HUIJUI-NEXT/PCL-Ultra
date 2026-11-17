# PCL Ultra 2.0.0 — 动态壁纸、全局材质与批量模组

V2正式发布以本页列出的已实现范围为准。重点是外观、媒体生命周期、全局材质与实用工具整合；不是最初路线图全部功能完成的声明。

## 新版界面

以下是本版本真实WPF控件离屏渲染，非完整桌面操作截图。用户提供的MP4只用于本地测试，未上传或随包分发。

![壁纸与全局材质](https://raw.githubusercontent.com/HuiJui-forge/PCL-Ultra/main/docs/screenshots/v2/wallpaper-material.png)

![批量模组下载入口](https://raw.githubusercontent.com/HuiJui-forge/PCL-Ultra/main/docs/screenshots/v2/batch-mods.png)

![诊断摘要](https://raw.githubusercontent.com/HuiJui-forge/PCL-Ultra/main/docs/screenshots/v2/diagnostics.png)

## 动态与静态壁纸

- PNG/JPG/JPEG后台限尺寸解码，JPEG支持EXIF方向处理。
- GIF支持透明局部帧、帧延时与disposal合成；WIC解码前扫描容器帧数与像素预算。限制120帧、2560像素边长及64 MiB保守估算预算，大动图建议MP4。
- MP4由Windows/WPF系统解码器播放，默认静音。支持音量、填充裁切/完整适应/拉伸/原始尺寸、循环、手动暂停。
- 隐藏、最小化、减少动画时暂停；失焦及游戏运行时暂停可选。
- 换源取消旧解码，视频独立实例与代际校验拒绝迟到事件；文件失效或解码错误回退背景，卸载释放文件。
- 真实1920×1080样本已验证播放位置、暂停恢复、最小化、片尾循环、换源与文件释放。其他编码兼容性取决于系统，不承诺任意MP4。

## 全局材质和字体

- 卡片背景透明度同步左侧栏与Ultra数据小卡片，阴影随表面淡出；正文、按钮和图标不随背景变淡。
- 顶栏背景透明度独立调节，壁纸延伸到顶栏后方；低透明度时建议增加壁纸遮罩以保证可读性。
- 圆角、描边、阴影强度、背景遮罩可调，提供三套起步预设。
- 参数停止调整约450ms自动保存，切页立即保存。修复回到启动页参数恢复的问题；主动点击“撤销本次调整”才恢复进入前设置。
- 内嵌Noto Sans CJK / 系统UI正文字体切换，正文与输入、密码、下拉样式共用字体资源；不重建未变化的字体，图标字体保持独立。
- 外观方案导入导出不包含壁纸路径或媒体文件，导入保留本机壁纸。
- 160套浅色强调配色增加名称/键/色相搜索；保留120动效组合与减少动画。120=12算法×10节奏。

## 批量下载模组（Modrinth）

- 输入多行项目链接或slug/ID，按当前所选实例精确匹配游戏版本与单一加载器。
- 先预览文件、required依赖、固定version_id依赖与Beta提示；保留Fabric API等必需依赖。
- 无匹配版本、固定依赖冲突、同名文件、不安全文件名/下载地址、缺哈希等都会阻止批次。
- release优先；无匹配release才允许Beta并提示，不接受Alpha。最多100文件、依赖深度12。
- 下载在实例同卷独立暂存；校验大小及SHA1/SHA512，安装前再次校验全部文件，不覆盖已有文件。失败回退本批次已提交文件。
- 任务队列查看进度/取消，失败暂存可能保留在实例`.ultra-batch`目录。

真实联网验收：1.20.1/Fabric的Sodium与Fabric API元数据匹配、下载到临时目录、哈希/大小验证后批次提交。未修改用户游戏目录。此功能不保证任意模组组合兼容，也不会自动删除不同文件名的旧模组。

## 实用功能与修复

- 环境诊断摘要先预览再导出，不读取原始日志、账号、令牌、代理或绝对路径。
- 实例模组页可后台导出文件名、启用状态、大小、SHA256清单；管理栏自动换行。
- Java准备内部异常正确显示启动失败和处理入口，主动取消保持取消语义。
- 新增联合维护者Yuyan9178345的程序内署名，保留上游作者与许可。
- 保留1.1的导航同步、任务强类型卡片、动态XAML兼容与JSON原子备份重构。

## 验证与性能记录

完整Release构建及更新策略、Dock、JSON/XAML、主题/动效、16类页面构造/部分边界、弹窗、配置跨进程、GIF像素对照、MP4生命周期、模组清单与批量计划测试通过。

20轮小GIF切换检查中，清除后无计时器/解码引用，句柄保持不变；一次GC后托管内存增量约0.7 MiB。该结果不是高清视频长期性能结论，不支持A/S级帧率承诺。

## 下载与升级

下载`PCL-Ultra-2.0.0-Windows.zip`，完整解压运行`PCL Ultra.exe`。Windows x64 / .NET Framework 4.8。包内包含运行依赖、使用说明、验证范围、字体OFL与软件许可、逐文件SHA256SUMS。

升级前退出旧版并备份PCL配置；不要覆盖或删除个人Minecraft实例、模组和存档。旧主题配置兼容。建议先独立目录体验。

## 已知限制

- 没有完整深色模式、桌面实时背景模糊/折射、自动替换更新或完整UI多语言。
- 共用控件与重点页面重制，不等于所有页面逐页重排。
- 未全面验收所有DPI/屏幕、长期视频CPU/GPU/内存、完整账号登录和游戏启动链路。
- 不保证字体在任何显示器绝对无锯齿；灰阶抗锯齿、Display排版和像素对齐是实际实现。
- 不以元数据或模组文件存在证明兼容性，使用前备份存档。

详见仓库`docs/QUICKSTART-2.0.md`和`docs/VALIDATION-2.0.md`。

## English

V2 adds local PNG/JPEG/GIF/MP4 wallpapers, persistent card/sidebar/title-bar materials, embedded/system body-font switching, portable appearance schemes, palette search, privacy-scoped diagnostics and mod-file manifests. Modrinth batch downloads resolve exact game/loader metadata and required pinned dependencies, preview the plan, stage and hash-check files, then install without overwriting existing files. Media and batch logic were tested with explicit fixtures; this is not a guarantee of every codec, mod combination or end-to-end game workflow. No full dark mode, live desktop blur, automatic updater replacement or complete UI localization is included.
