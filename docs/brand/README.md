# PCL Ultra 2 Pro 品牌素材

当前品牌以用户明确指定的角色原图为准。角色、猫、圆环和原画内容来自用户提供素材，**不是本项目生成脚本原创的角色或原画**。处理流程只做透明背景、尺寸派生、图标裁切与启动图排版，没有调用图像生成服务，也没有重绘或替换吉祥物。

## 当前资源

| 文件 | 规格与用途 |
| --- | --- |
| `source/mascot-original.jpg` | 1254 × 1254，用户提供的 JPEG 原图，原字节保留 |
| `ultra-pro2-logo.png` | 1254 × 1254，完整形象、透明角，供 README 与网页使用 |
| `ultra-pro2-logo-512.png` | 512 × 512，完整形象派生图 |
| `../../Plain Craft Launcher 2/Images/UltraPro2Logo.png` | 同一高分辨率透明主标，供启动器资源使用 |
| `../../Plain Craft Launcher 2/Images/UltraPro2Icon.ico` | 16、24、32、48、64、128、256 像素 Windows 图标 |
| `../../Plain Craft Launcher 2/Images/UltraPro2Splash.png` | 900 × 480，保留此吉祥物的简洁圆角启动图，文字为 PCL Ultra 2 Pro |
| `icons/` | ICO 各分辨率的 PNG 原帧，便于逐尺寸检查 |
| `asset-audit.json` | 原图校验值、透明处理计数、尺寸验收记录 |

## 透明背景处理

仅从图片四边出发，使用四连通洪泛识别最大 RGB 分量不超过 18 的近黑背景，将该边缘连通区域设为透明。**不使用全图黑色键控**；未与边缘连通的内部深色像素保持完全不透明。该保守策略用于避免误删衣服、耳机、发饰、猫咪屏幕与画内深色线条。JPEG 原有轮廓保持，尺寸缩放使用 Pillow Lanczos。

主标和 64 像素及以上图标保留完整角色、猫与圆环。16／24 像素图标使用面部聚焦裁切；32／48 像素使用更宽的角色与猫裁切。这些裁切只用于小尺寸可读性，不改变主标中的完整形象。

## 复现

在安装 Pillow 的 Python 环境中运行：

```powershell
python docs/brand/build-brand-assets.py --preview-dir <预览输出目录>
```

脚本使用 Windows 微软雅黑字体进行启动图文字排版，不下载字体或外部工具。

## 旧概念归档

此前脚本绘制的 U2 几何概念已停用，保存在 `archive/retired-u2-concept/`，只供历史参考。旧的 `ultra-pro2.svg` 已移出当前品牌入口，避免与用户指定的当前吉祥物混淆。README 与产品应使用本目录的 `ultra-pro2-logo.png`。
