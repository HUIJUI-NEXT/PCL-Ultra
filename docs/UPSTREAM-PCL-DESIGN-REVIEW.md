# 原版 PCL 2.14 视觉与交互实现审查

> 后续说明：截至2026-11-20本地2.1.2，主窗口采用原生不透明窗口与Auto文字渲染，新安装默认更纱UI原三字重，已有有效字体选择保留。本文保留此前对照过程；历次实测边界见 [PERFORMANCE-AND-FONT-FIX.md](PERFORMANCE-AND-FONT-FIX.md)，本轮范围见 [GLOBAL-POLISH-2.1.2.md](GLOBAL-POLISH-2.1.2.md)。


## 依据与范围

- 上游：`Meloong-Git/PCL`。
- 固定 tag：`2.14.0.0`。
- 固定 commit：`ade6e04c6eab65e945b0fc51faae1ba8e714245c`，本文不使用随时间变化的 `main` 分支作依据。
- 本轮只读副本：当前 Codex chat 的 `work/upstream-pcl-2.14/`；文件名中的 `Controls__` 对应上游 `Controls/` 路径。
- 审查对象：MyCard、MyDropShadow、MyButton、Application、FormMain。本审查只读对照上游；当前分支采纳的修改见下文。以下区分源码事实、采纳建议与验收要求。

| 固定上游源路径 | 本地副本 |
| --- | --- |
| [Plain Craft Launcher 2/Controls/MyCard.vb](https://github.com/Meloong-Git/PCL/blob/ade6e04c6eab65e945b0fc51faae1ba8e714245c/Plain%20Craft%20Launcher%202/Controls/MyCard.vb) | `Controls__MyCard.vb` |
| [Plain Craft Launcher 2/Controls/MyDropShadow.vb](https://github.com/Meloong-Git/PCL/blob/ade6e04c6eab65e945b0fc51faae1ba8e714245c/Plain%20Craft%20Launcher%202/Controls/MyDropShadow.vb) | `Controls__MyDropShadow.vb` |
| [Plain Craft Launcher 2/Controls/MyButton.xaml](https://github.com/Meloong-Git/PCL/blob/ade6e04c6eab65e945b0fc51faae1ba8e714245c/Plain%20Craft%20Launcher%202/Controls/MyButton.xaml) | `Controls__MyButton.xaml` |
| [Plain Craft Launcher 2/Controls/MyButton.xaml.vb](https://github.com/Meloong-Git/PCL/blob/ade6e04c6eab65e945b0fc51faae1ba8e714245c/Plain%20Craft%20Launcher%202/Controls/MyButton.xaml.vb) | `Controls__MyButton.xaml.vb` |
| [Plain Craft Launcher 2/Application.xaml](https://github.com/Meloong-Git/PCL/blob/ade6e04c6eab65e945b0fc51faae1ba8e714245c/Plain%20Craft%20Launcher%202/Application.xaml) | `Application.xaml` |
| [Plain Craft Launcher 2/FormMain.xaml](https://github.com/Meloong-Git/PCL/blob/ade6e04c6eab65e945b0fc51faae1ba8e714245c/Plain%20Craft%20Launcher%202/FormMain.xaml) | `FormMain.xaml` |

## 结论：恢复分层绘制，保留已经完善的产品能力

值得恢复的是原版的层次关系和局部反馈，不是原样退回 5 像素圆角、白底和旧导航。普通卡片应先靠干净表面、轻阴影与留白建立层级；输入框、可操作区域和键盘焦点再使用明确描边。不能把每个面板都做成带强轮廓的按钮。

### 1. 卡片：MainChrome 独立阴影比叠加 Effect 更接近原版

源码事实：上游 `MyCard.vb:65–74` 将 `MyDropShadow`、半透明单色 `MainBorder`、正文 `MainGrid` 分开作为兄弟节点；卡片背景没有默认硬描边，也没有标题装饰 Accent。阴影半径为 3，卡片圆角为 5。上游 `MyCard.vb:138–161` 的 idle/hover 不透明度是 `0.07/0.4`，颜色和不透明度以 90ms 过渡。

采纳：

- 恢复可见的 `MainChrome`，去掉 `MainBorder.Effect` 与第二套 `DropShadowEffect`，保留正文和背景的分离关系。
- 保留现代 14 圆角及用户 `CardRadius`；`MainChrome.CornerRadius` 与 `MainBorder.CornerRadius` 必须同步。
- 采用更克制的 `0.07/0.16` idle/active，而不是照搬上游较强的 `0.4` hover；乘以 `CardShadow × CardOpacity`，高对比时为 0。
- 普通卡片的描边使用单独的弱 `CardBorder` 语义角色；输入框继续使用较明确的 Input Border。键盘焦点保留至少 2 的清晰轮廓，即使普通描边设置为 0。
- 去掉所有普通卡片的重复标题 Accent；保留标题文字层级、合理留白及可折叠箭头。

边界：之前的 Effect 通常只挂在 `MainBorder` 上，正文是它的兄弟节点；移除 Effect 能改善阴影层次与渲染开销，但不能据此声称所有正文锯齿都是 Effect 导致的。`BorderChild` 的自定义内容例外，也需检查是否被放进效果子树。

### 2. MyDropShadow：保留现有原生画刷与几何实现

源码事实：上游 `MyDropShadow.vb:55–167` 通过四边、四角与中心区域绘制阴影，使用 `GuidelineSet` 对齐分区边界；`188–202` 的渐变衰减系数依次为 `1 / 0.74336 / 0.38053 / 0.12389 / 0.02654 / 0`，不是一圈均匀黑边。画刷、渐变集合和几何被冻结并缓存。当前本地 `Controls/MyDropShadow.vb` 与该固定上游副本的 SHA256 相同。

采纳：直接复用该绘制器，不用更大 BlurRadius 的 Effect 重新模拟它。负 Margin 要与 ShadowRadius 配套，并保留底部 `GetWPFSize(1)` 的物理像素补偿；现代 5 半径阴影可与 14 圆角配合，不需要连同旧 3/5 数值一起回退。

注意：该上游缓存的共享匹配键只比较颜色和圆角，没有比较 ShadowRadius。当前 MyCard 都使用相同 ShadowRadius，不构成当前阻塞；若以后在同色、同圆角的不同实例上混用多个 ShadowRadius，应一并扩展缓存键，不能仅增加新预设数值。

### 3. 按钮：恢复克制反馈，不恢复长时间挤压或鼠标限定

源码事实：原版 `MyButton.xaml` 使用普通 Border，外层 `UseLayoutRounding=False`、`SnapsToDevicePixels=False`，文字单独使用 `Display` 与 `SnapsToDevicePixels=True`。边框/文字颜色随 normal、highlight、red、disabled 状态改变；hover 才为背景加入浅色。按下缩放先至 `0.955`，随后 700ms 再缩小 `0.01`；松开后回到 1。

采纳：保留普通圆角 Border 和 hover 才出现的背景差异，默认状态不要像被选中的高亮卡片。现代圆角 8–9、轻微按压至约 `0.975` 已足够；保留文字颜色与边框色统一的状态语言。

不采纳：不恢复只依赖鼠标按下/松开的旧触发方式，也不恢复 700ms 持续挤压。当前 Enter/Space、失焦/卸载取消按压、disabled 禁止触发、减少动画时立即收敛的能力必须保留。默认 Cursor 应在 Style setter，避免本地 `Hand` 压住 disabled 的 Arrow；搜索按钮的 filled 默认值同样不能压住 hover/focus trigger。

## 原版清晰度策略：按对象区分，不是全局开关

| 源码事实 | 采纳 / 不采纳 |
| --- | --- |
| `FormMain.xaml:14` 的外层 PanBack 开启布局取整与像素吸附；`93` 的 PanForm 关闭二者 | 保留静止外壳对齐；有分数位移/缩放的内层不必全部强制取整。不能把全局 True 等同于“开启抗锯齿”。 |
| 原版按钮外框不取整，按钮文字单独 Display + Snap=True | 对文字、细直线与可缩放边框分别设置；检查 100%/125%/150% DPI 的最终落点，避免缩放动画中的跳动。 |
| `FormMain.xaml:117` 的 Logo Path 明确不吸附，StrokeThickness 为 2.2 | 矢量斜线和曲线保持几何抗锯齿；不要全局使用 Aliased，也不要强行把每个 2.2 改为整数。 |
| 原版 Application TextBlock 样式没有全局强制 Grayscale / Display；仅指定原字体、字号和颜色 | 当前透明窗口采用 Grayscale 有其一致性考虑，但应与系统字体/Noto Sans CJK 实测比较。字体字重、字面大小、DPI、变换与背景共同影响观感，不能只切一个 TextRenderingMode 就宣称恢复原版清晰度。 |
| 原版 ImgBack、ImgTitle 使用 LowQuality，PanMainRight/Left 的位图缩放为 NearestNeighbor | 不照搬。用户提供的高分辨角色 Logo、照片/头像及普通图片继续使用 HighQuality；NearestNeighbor 仅适合明确的像素皮肤等像素素材，不作为整页继承默认值。 |
| MyDropShadow 自身使用 GuidelineSet 与冻结画刷 | 这是该绘制器具体的分区对齐/缓存策略，应直接保留，不用截图背景或伪阴影图片代替。 |

说明：SnapsToDevicePixels、UseLayoutRounding、BitmapScalingMode 和文字渲染模式解决的是不同问题。表中对目的与取舍的说明是基于源码结构的工程判断，不冒充上游作者给出的设计声明。

## 保留的 Ultra 2 Pro 能力与品牌

- 全局 Frost/Porcelain/Graphite/Custom 语义主题与用户调色继续保留，不恢复硬编码白底黑字。
- 卡片透明度与顶栏表面透明度继续独立；正文、图标、按钮内容不随表面透明度变淡。
- 保留键盘焦点、disabled、紧凑导航 footer、减少动画、原有业务回调及失败状态，不因视觉恢复而回退功能。
- 当前品牌始终使用用户提供的完整角色/猫/圆环素材。上游 PCL 的原 Logo 与已经停用的 U2 几何概念都不是当前产品 Logo；来源与透明处理见 `brand/README.md`。

## 针对本轮改动的验收

1. MyCard 的可见阴影来自 MainChrome；MainBorder.Effect 与 Card.Effect 均为空，不叠加第二圈阴影。
2. idle/active/high-contrast、CardOpacity=0/0.5/1 分别验证；CardOpacity=0 时阴影为 0，文字元素 Opacity 仍为 1。
3. TitleOpacity=0/0.5/1 只改变 Chrome 表面；与 CardOpacity 交叉组合测试，Chrome 与 SurfaceRaised 不共享同一个可变画刷。
4. 已加载窗口中切换全局材质，检查标题、正文、下拉、footer 和输入框；不要把未挂载窗口的离屏资源缓存误报为生产切换故障。
5. 正常/hover/按下/键盘焦点/disabled/卸载逐一检查按钮；按一次 Enter/Space 只能执行一次。
6. 860、1000、1180 窗宽下确认紧凑 footer 图标居中、标签收起、ToolTip/自动化名称保留；导航长列表可滚动。
7. 使用用户原 Logo 的 PNG/ICO，检查 16/24/32/48 原生尺寸与 125%/150% DPI；不要用屏幕缩放后的缩略图证明原生清晰度。

## 本轮只读副本 SHA256

```text
EEC893A69388B9157C12C86183E8F00E27BE29A371DD56E3F7F898158303FF01  Controls__MyCard.vb
DA81166813E37F008F5D68CC4BDDD4774D526405EFE35DB5109897B103AEE765  Controls__MyDropShadow.vb
C4C042B263BE82B155841EB3072B13B60BC4F235B0970A6DEDBFEEB7B511CBE4  Controls__MyButton.xaml
602207BE24CBAB6BBEFB1F8B56AE3A546B45EF1CB9453C1E8549CDE89A4499F4  Controls__MyButton.xaml.vb
FA4041D6C899DD1FF4D4AD6D8E605F99D3276608441C9937EBE1E772783212DC  Application.xaml
A0A39FC73017A028EA1A520361142FA0149C832364D5F8F395BD12F147D425B1  FormMain.xaml
```
