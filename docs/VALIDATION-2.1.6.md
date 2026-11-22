# PCL Ultra 2 Pro · 2.1.6 验证记录

日期：2026-11-23。本文只记录本轮实际执行过的检查，不替代真实登录、真实组网与真实游戏启动验收。

## 构建与打包

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Configuration Release
```

- MSBuild Release 通过，0 错误 0 警告；同一轮命令内完成 53 组运行时/离屏测试与便携包打包。
- 便携包：`artifacts/PCL-Ultra-2-Pro-2.1.6.0-Release-<id>.zip`，约 79.8 MB。
- 包内包含 `验证范围.md`、`改造清单.md`、`使用说明.md`、`LICENCE` 与 MiSans / Sarasa 字体许可及来源文件。
- 主程序 `PCL Ultra.exe` SHA-256：`72B02CF850F682EEF28D5DC102BA5A74689DAF0CC2CF94172DBFE40D85B4D5EB`。

## 回归结果

整轮 53 组全部 PASS、0 FAIL。代表性数字：

| 检查 | 结果 |
| --- | --- |
| 页面转场 page-transitions | 828 项 |
| 弹出层 pro-popup-polish | 1,140 项 |
| 页面细节 page polish | 4,633 项 |
| 表面细节 surface polish | 1,551 项 |
| 输入细节 pro-input-polish | 164 项 |
| 密度 density | 416 项 |
| MiSans 字体（11 个隔离进程） | 414 项 |
| 工作区第二轮 workspace-round2 | 373 项 |
| 共享输入控件 hex-shared-controls | 600 / 1,000 项两档 |
| 六边形表面 pro-hex-surface | 46 项 |
| 原生窗口 pro-native-window | 91 项，DPI 96、PMv2、DWM 圆角支持 |
| 外壳策略 pro-shell-policy | 80 项（窗口几何/阴影曲线/主题解析） |
| 外观存储 materials | 写入 133 项、读取 4 项 |
| 工作室 studio | 136 项（600/1000 宽度） |
| 头像 avatar | 40 项（隔离解码、裁切、原子存储） |
| 任务发现 task-discovery | 47 项 |
| 指挥台命令 command-center | 33 项（35 条命令目录） |
| 动效引擎 motion-engine | 39 项 |
| 首页/游戏库 home-library | 159 项 |

- 本轮为本机当前构建的隔离回归，未修改用户游戏目录与账号数据。
- `pro-popup-polish` 在整轮中曾因焦点时序失败一次（`Long menu lost its focused native item`），单独重跑 1,140 项全通过；该项对前台焦点敏感，属抖动。

## 本轮改动要点

- 全局文字渲染由 `Display` 改为 `Ideal` + `ClearType`，中文与 11.5–15 px 小字不再硬边；标题品牌区改为 MiSans 单行字标 + 内嵌「2 PRO」徽章。
- 壁纸/装饰层 `IsHitTestVisible="False"`，不再吞掉页面点击。
- 游戏库搜索占位提示按输入内容显隐。
- 头像编辑器支持直接使用当前角色皮肤、拖入图片文件。
- 新增第三方（LittleSkin / Authlib）登录入口与认证服务器切换。
- 新增「联机房间」EasyTier 组网窗口（下载核心、网络名/密码/共享节点、DHCP 或固定网段、日志与虚拟 IP、复制联机信息），并注册命令面板 `multiplayer`。

## 未验证

- 真实 LittleSkin / Authlib 账号登录、令牌刷新与皮肤上传。
- 真实 EasyTier 组网：本机未提供 `easytier-core.exe`，未验证虚拟网卡创建、NAT 穿透、跨公网延迟与多人同时在房间。
- 真实 Minecraft 启动、局域网开放与好友加入。
- 其他 DPI、显卡、多显示器组合下的视觉验收。
- Windows 7 / 早期 Windows 10 上的 DWM 圆角与字体回退。
