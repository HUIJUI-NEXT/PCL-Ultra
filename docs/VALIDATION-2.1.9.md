# PCL Ultra 2 Pro 2.1.9 验证记录

## 构建

```
pwsh -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Configuration Release
```

本轮构建退出码 0，53 组运行时测试全部 PASS、0 FAIL。

## 回归重点

| 项目 | 结果 |
| --- | --- |
| 页面与材质（page polish / surface polish） | PASS |
| 卡片透明度契约（settings-persistence） | PASS |
| 弹窗表面与圆角（page-layout / popup polish） | PASS |
| 输入、焦点与按钮命中（input polish） | PASS |
| 壁纸运行时（wallpaper-runtime / media-host） | PASS |
| 命令面板 33 项、工作室、头像、任务发现 | PASS |
| 内置 EasyTier 资源随程序集打包 | 已在包内，首次打开联机房间解压 |

## 主程序

- 文件：`PCL Ultra.exe`
- 大小：144,325,120 字节
- SHA-256：`78D3FD55D6518F570E1FE6AE15BDA4EE46243FCDDBA30CA7B6516BC915D496A0`

## 未验证

- 真实 LittleSkin 登录、真实 EasyTier 组网、真实 Minecraft 启动未在本机执行。
- 仅在 1920×1080 / 100% DPI 下目视确认玻璃观感，其他 DPI 与显卡未验收。
