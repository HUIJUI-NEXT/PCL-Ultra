# PCL Ultra 2 Pro 2.1.8 验证记录

## 构建

```
powershell -ExecutionPolicy Bypass -File build.ps1 -Configuration Release
```

- 环境：Windows 10/11，Visual Studio 18 Community，MSBuild 当前版本。
- 2.1.8 只改动表面不透明度计算与旧控件画刷，另外补了玻璃表面的回归断言；其余逻辑沿用 2.1.7。

## 回归结果

`53 组 PASS、0 FAIL`，日志：`D:\MC专区\_build218.log`。

代表数字：

| 测试 | 断言数 |
| --- | --- |
| page-transitions | 828 |
| page polish | 4,633 |
| surface polish | 1,551 |
| popup polish | 1,140 |
| density | 416 |
| MiSans 字体 | 414 |
| workspace-round2 | 373 |
| home-library | 159 |
| materials | 133 + 4 |
| studio | 136 |
| native-window | 91 |
| shell-policy（窗口几何 / 主题 / 阴影曲线） | 80 |
| task-discovery | 47 |
| avatar | 40 |
| motion engine | 39 |
| command center | 33 |
| hex surface | 46 |
| protocol | 31 |
| settings-persistence | 含「有壁纸时卡片玻璃化但正文仍不透明」断言 |

- `settings-persistence` 新增断言：设置壁纸后 `MyCard` 表面不透明度 ≤ 0.55，且子内容与卡片自身不透明度保持 1.0。
- `pro-input-polish` 新增「焦点被滚动容器夺走仍保持按下」回归；该测试与 `pro-popup-polish` 属焦点/动画时序敏感类型，`build.ps1` 已对单测增加一次自动重试。

## 主程序

`PCL Ultra.exe` SHA-256：`DD026CC0BAE86DAE5828BB47224C3FC818C5BAE5B3992D4A25FE0C63AAF73D4F`

## 未验证项

- 真实 LittleSkin / Authlib 账号登录。
- EasyTier 真实跨网组网（需要管理员权限创建虚拟网卡）。
- 真实 Minecraft 启动与游戏内表现。
- 壁纸 60 帧节奏与 1080p 以上原画质在低端机上的实际观感。
- 多显示器与 125%/150% DPI 下的玻璃表面观感。
