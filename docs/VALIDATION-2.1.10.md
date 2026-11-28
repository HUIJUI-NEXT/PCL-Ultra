# PCL Ultra 2 Pro 2.1.10 验证范围

## 构建

```powershell
.\build.ps1 -Configuration Release
```

## 回归结果

- 53 组隔离回归全部 PASS，构建脚本退出码 0。
- 覆盖：页面切换、页布局、弹窗玻璃、表面精调、输入打磨、命令面板、工作室、头像、任务发现、材质、密度、MiSans、工作区、壳层策略、原生窗口、命令中心、媒体宿主、壁纸运行时等。
- 代表数字：page polish 4,633；surface polish 1,551；popup polish 1,140；page transitions 828；density 416；MiSans 414；workspace-round2 373；studio 136；materials 133 + 4；native-window 91；shell-policy 80；avatar 40；task discovery 47；command center 33；motion 39；GIF/视频宿主全部通过（MP4 需 `-Mp4Fixture`）。

## 主程序

- 文件：`PCL Ultra.exe`
- 大小：144,326,656 字节
- SHA-256：`EAAA3870B95882875DFB6E9A5C56D717183840A8E346F606A4D0A0D683A1EDE9`

## 已人工验证

- 2.1.10 可启动，玻璃卡片、动态壁纸、字标与标题徽章正常。
- 「更新与支持」出现「赞助作者」；Ctrl+K 可检索到「赞助作者」。
- 第三方登录页在未配置服务器时会自动落到 LittleSkin 预设（代码路径）。

## 未验证

- 真实 LittleSkin 账号登录（仅验证 validate 请求可到达服务器）。
- 真实整合包导出到磁盘；本轮只保证失败会写入 `Log1.txt` 并弹出提示。
- 真实 Minecraft 启动、其他 DPI 与显卡环境。
