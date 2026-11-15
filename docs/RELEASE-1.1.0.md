# PCL Ultra 1.1.0 Preview — 160 色与核心重构

本次是 **预览发布**。完成核心模块与共用界面改造，提供可运行完整包；仍有未完成的逐页视觉审稿和端到端业务测试。

## 界面预览

以下图片由本版本真实 WPF 控件与编译资源离屏渲染，非桌面操作截图；未执行联网搜索或加载真实账号数据。

![导航材质与字体](https://raw.githubusercontent.com/HuiJui-forge/PCL-Ultra/main/docs/screenshots/v1.1/navigation.png)

![外观工作室](https://raw.githubusercontent.com/HuiJui-forge/PCL-Ultra/main/docs/screenshots/v1.1/appearance-studio.png)

![默认主页卡片](https://raw.githubusercontent.com/HuiJui-forge/PCL-Ultra/main/docs/screenshots/v1.1/home-card.png)

![资源搜索布局](https://raw.githubusercontent.com/HuiJui-forge/PCL-Ultra/main/docs/screenshots/v1.1/resource-search.png)

![150% 字体样张](https://raw.githubusercontent.com/HuiJui-forge/PCL-Ultra/main/docs/screenshots/v1.1/typography-150.png)

## 外观升级

- 160 套全局浅色强调配色，保留旧52套主题键；配色面板有色条、选中态和滚动区域。不是160套独立深浅主题。
- 默认标题栏按叠加后的背景亮度限制过亮颜色，改善白字对比度；自定义标题图片不在此保证范围。
- 内嵌 Noto Sans CJK SC Regular；正文、输入框、占位文字统一排版。导航使用 Segoe UI / Microsoft YaHei UI。
- Display排版、灰阶抗锯齿和像素对齐；动画结束清理变换与时钟。屏幕、DPI和显卡会影响观感，不能承诺绝对无锯齿。
- 共用卡片、按钮、列表、下拉、输入、提示及三类弹窗更新圆角、层次和间距。
- Dock去除文字容器阴影和亮白高光条，改为轻半透明表面；保留局部文字覆盖、点击、拖动、吸附以及键盘导航。
- 120个入场组合：12种运动方式×10档节奏，可预览并持久化。支持减少动画。

## 结构与稳定性

- 启动介绍、更新请求和发布策略拆分；首次介绍确认后保存；关于页可再次打开。
- 启动及运行中每10分钟检查官方正式Release；支持稍后24小时和跳过当前版本，无令牌、无自动执行安装包。
- 任务卡片使用强类型控件，消除拼接XAML和固定子项序号；隔离同名任务，修复失败重试和取消顺序。
- 修复Ultra页面编号10被当成导航数组下标、同项拖动不回位、帧事件卸载泄漏、功能隐藏提前返回等问题。
- 默认主页显示所选实例状态；自定义主页构造失败可重试并保留回退。
- 代理、主题JSON原子写入与有效备份；关闭自定义代理恢复系统默认代理。
- 环境扫描转后台并拒绝过期结果，网络诊断并行且防重复点击。
- 构建脚本统一还原、编译、回归、打包及哈希清单；CI上传完整运行包。

## 验证

Release构建及92项发布策略断言通过；Dock交互和生命周期、JSON/XAML、160配色、120预设创建与结束状态、16类页面构造/部分边界、三类弹窗、任务失败重试、快速切页、跨进程外观配置恢复均已测试。曾在隔离目录启动并记录页面切换。

未完整验收：所有页面的像素级视觉效果、多显示器高DPI、真实微软/第三方登录、完整游戏下载与游戏启动。界面仍以中文为主，五语言指文档。

## 下载与升级

下载 `PCL-Ultra-1.1.0-preview.zip`，完整解压后运行 `PCL Ultra.exe`。不要只复制exe，包内包含依赖DLL、配置、使用说明、软件许可、字体OFL及SHA256SUMS。

升级前正常退出旧启动器并备份PCL配置。请勿删除或覆盖个人 `.minecraft`、模组与存档；推荐先在独立目录体验。运行要求：Windows x64、.NET Framework 4.8。

本预览版不会作为稳定版自动更新推送；已有更新检测器只检查正式Release。
