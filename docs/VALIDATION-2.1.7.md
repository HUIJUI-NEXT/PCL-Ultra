# PCL Ultra 2 Pro 2.1.7 验证记录

## 构建

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Configuration Release
```

- 构建结果：**0 错误**
- 主程序：`PCL Ultra.exe`，SHA-256 `58459C1DA25F9B7F91EB044A652F49733E52F13062520C88DB327AE7D0703CB1`
- 便携包：`artifacts\PCL-Ultra-2-Pro-2.1.7.0-Release-<guid8>.zip`（约 89 MB，含 EasyTier 内置核心）

## 回归结果

**53 组测试全部 PASS，0 FAIL。** 代表性数字：

| 测试 | 结果 |
| --- | --- |
| page-transitions | 828 断言（含动画开启、时钟清理、快速替换） |
| page-layout | 16 个页面构造 + 三套弹窗表面（18px 圆角、主题画刷） |
| popup polish | 1,140 检查（原生菜单、三种材质、密度） |
| page polish | 4,633 检查 |
| surface polish | 1,551 断言（真实截图像素、滚动、无文字 Effect 继承） |
| settings-persistence | 外观持久化、跨进程恢复、卡片透明度不污染正文 |
| shell-policy | 80 断言（窗口几何、阴影曲线、系统主题映射） |
| materials | 133 + 4 断言 |
| motion engine | 39 检查 |
| MiSans typography | 414 检查 / 11 个隔离进程 |
| workspace round2 | 373 断言 |
| density | 416 断言 |
| home/library | 159 检查 |
| hex surface | 46 检查 |
| studio | 136 断言（600 / 1000 宽离屏渲染） |
| avatar | 40 检查 |
| task discovery | 47 检查 |
| command center | 33 检查（35 条命令目录） |
| wallpaper runtime | 真实窗口 GIF 播放/暂停/减少动画/隐藏不暂停/缺文件回退/解码竞态清理 |
| media host | PNG/JPEG/GIF 解码、锁释放、取消 |

## 本轮重点验证

- 滚动页内按钮点击：`pro-input-polish` 167 检查，含“焦点被滚动容器短暂夺走后仍完成点击”的回归断言。
- 版本卡片展开：卡片根补透明背景后，标题行任意位置可命中并折叠/展开（`MyCard` 手动验收）。
- 页面切换动画：`UltraMotion.Enabled` 不再受 Windows “在窗口内动画控件”硬性关闭，`page-transitions` 828 断言通过。
- 网络请求：`User-Agent` 改 ASCII 令牌后，发现页可正常返回 70 项缓存与 Modrinth 列表。
- 内置 EasyTier：首次打开联机房间自动解压 6 个文件到启动器目录，`core-exists=True`。

## 未验证项

- 真实 LittleSkin / Authlib 账号登录。
- 真实 EasyTier 跨网络组网（仅验证核心解压、窗口交互与本机配置读写）。
- 真实 Minecraft 启动与游戏内表现。
- 100% / 125% 之外的 DPI 组合、多显示器与不同显卡驱动。
- `pro-popup-polish` 与 `pro-input-polish` 已知存在焦点时序抖动，偶发失败需单独复跑确认。
