# PCL Ultra 2 Pro · 2.1.6

本地开发构建，2026-11-23，程序版本 `2.1.6.0`。本轮针对真实使用反馈：文字与按钮的清晰度、标题字标、点击穿透、账号与联机的实用性。未提交、推送或发布 GitHub Release。

## 本轮改动

- **文字清晰度**：全局 `TextFormattingMode` 从 `Display` 改为 `Ideal`，窗口文字改用 ClearType 渲染。小字号中文与按钮标签不再出现硬边锯齿；不再依赖 11.5/12/15px 下的像素对齐取整。
- **标题字标重做**：去掉 Segoe UI Light 的「PCL + ULTRA」拼接与固定 170px 定位的徽章；字标改为 MiSans 的「PCL」（Bold）与「ULTRA」（Medium，弱化色），「2 PRO」徽章进入同一 StackPanel，间距 9px，窗口宽度变化与字体替换都不会错位。
- **点击穿透修复**：壁纸层 `UltraWallpaperHost` 设为 `IsHitTestVisible="False"`。此前壁纸覆盖整窗且参与命中测试，会吞掉透明区域的点击，是「大部分按钮点不了」的主要嫌疑。
- **游戏库搜索提示**：占位提示改用代码在文本变化时显式切换可见性，不再依赖 `DataTrigger` 的绑定时机；清空搜索后提示会回来。
- **头像增强**：头像编辑器新增「用角色皮肤」按钮，直接取当前角色的 Minecraft 皮肤脸；窗口支持把 PNG/JPG 拖入编辑；仍保留选择文件、旋转、缩放与恢复默认。
- **第三方账号**：启动页登录方式增加「第三方」，支持 LittleSkin 预设与自定义 Authlib 认证服务器；"更换认证服务器"入口在邮箱登录页，选好后写回当前实例或全局缓存；取消选择会回到原来的登录方式。
- **EasyTier 联机房间**：工具工作台顶部新增「联机房间」，也可用 Ctrl+K 搜索「联机」。填写网络名称/密码/共享节点后启动 `easytier-core`，窗口显示运行日志与本机虚拟 IP，并可复制联机说明发给朋友。核心不随启动器分发，首次使用需下载放到启动器目录或 `EasyTier` 子目录。
- **快捷命令**：新增 `multiplayer`，总数 35 条。

## 兼容与迁移

- 外观配置 Schema 仍为 3，新增字段缺失时使用默认值。
- 新增设置键与配置文件：联机配置写入 `UltraMultiplayer.json`，日志写入 `UltraMultiplayer.log`，均在启动器数据目录。
- 第三方登录使用既有 `CacheAuthServer*` / `VersionServer*` 与 `LoginPageType=4`，不改动原有正版与离线流程。
- 旧的 PCL 描边标题字形不再显示，品牌统一为新的 MiSans 字标；`ProLogoType=3` 的自定义标题图仍然生效。

## 已知限制

- EasyTier 需要创建虚拟网卡，部分系统会要求管理员权限；启动器以普通权限运行时可能启动失败，日志会给出提示。
- 联机窗口只负责组网与信息复制，不自动进入世界、不修改 Minecraft 的局域网端口。
- 未在本轮验证真实 LittleSkin 账号登录、真实 EasyTier 组网与真实 Minecraft 联机。

本版验证范围与未验证项见[2.1.6 验证记录](VALIDATION-2.1.6.md)。
