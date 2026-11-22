<div align="center">

<img src="docs/logo.png" width="120" alt="PCL Ultra logo" />

[![Organization](https://img.shields.io/badge/org-HuiJui--forge-2ea44f?logo=github&logoColor=white)](https://github.com/HuiJui-forge)
[![Telegram](https://img.shields.io/badge/Telegram-Group-26A5E4?logo=telegram&logoColor=white)](https://t.me/Huijui123)
[![Telegram](https://img.shields.io/badge/Telegram-Channel-26A5E4?logo=telegram&logoColor=white)](https://t.me/HuiJuiSU)
[![QQ](https://img.shields.io/badge/QQ%20Group-Join-12B7F5?logo=tencentqq&logoColor=white)](https://qm.qq.com/q/iEtfx0tE9W)
[![License](https://img.shields.io/badge/license-PCL%20Distribution%20License-orange)](LICENCE)
[![Release](https://img.shields.io/github/v/release/HuiJui-forge/PCL-Ultra?label=release&color=blue)](../../releases)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)](#系統需求)
[![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)](#系統需求)
[![VB.NET](https://img.shields.io/badge/VB.NET-WPF-512BD4?logo=visualstudio&logoColor=white)](https://learn.microsoft.com/dotnet/visual-basic/)
[![Docs](https://img.shields.io/badge/docs-5%20languages-8A2BE2)](#語言)
[![Last commit](https://img.shields.io/github/last-commit/HuiJui-forge/PCL-Ultra?label=last%20commit&color=green)](../../commits)

# PCL Ultra

**基於 PCL 2.14 官方開原始碼重新編譯並深度改造的 Minecraft 啟動器**

不是換皮 — 原始碼重新編譯 + 原始碼層改造。

[简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · **繁體中文** · [Русский](README.ru.md)

<a href="https://github.com/Meloong-Git/PCL">上游 PCL</a> · <a href="../../issues">回報問題</a> · <a href="../../issues/new">功能建議</a> · <a href="../../releases">更新日誌</a>

</div>

> **此翻譯停留在 2.0.0。** 目前版本為 **2.1.9**，最新介紹請看 [README.md](README.md)，變更請看 [docs/RELEASE-2.1.9.md](docs/RELEASE-2.1.9.md)。



## 版本 2.0.0

[發行與下載](https://github.com/HuiJui-forge/PCL-Ultra/releases/tag/v2.0.0) · [詳細更新](docs/RELEASE-2.0.0.md)

新增PNG/JPEG/GIF/MP4本機桌布、卡片/側欄/頂欄透明度、外觀自動儲存、字型切換與方案匯入匯出。提供160套強調配色搜尋、120個動效組合、診斷摘要預覽和模組雜湊清單。Modrinth批次下載會精確比對遊戲版本、載入器及必要依賴，先預覽、暫存和驗證雜湊，不覆蓋既有檔案。

介面仍以簡體中文為主。完整深色模式、桌面即時模糊、全部頁面重排與完整登入/遊戲啟動驗收尚未完成。下方為歷史圖片，請以[V2控制項渲染圖](docs/screenshots/v2)與[驗證範圍](docs/VALIDATION-2.0.md)為準。

![頂欄玻璃 Dock · 滑塊蓋到哪裡，哪一段文字才變色](docs/screenshots/screenshot-06-dock-cover.png)

---

## 這是什麼

PCL Ultra 是 [PCL](https://github.com/Meloong-Git/PCL)（Plain Craft Launcher）的深度客製分支：

- **保留原版全部功能**：下載、啟動、版本管理、Mod 管理、整合包、資源包、光影包……
- **重做頂欄導覽**：玻璃 Dock，可點擊、可拖曳、放開吸附、逐像素覆蓋高亮
- **新增 Ultra 面板**：主題、效能、代理、個性化背景、帳號、網路體檢、下載加速
- **全域視覺重製**：卡片、清單、按鈕、輸入框、下拉框、捲軸
- **主題系統**：預設藍 / 冷青 / 暖橙 / 中性

## 截圖

| 啟動頁 | 下載頁 |
|---|---|
| ![啟動頁](docs/screenshots/screenshot-01-launch.png) | ![下載頁](docs/screenshots/screenshot-02-download.png) |

| Ultra 面板 | 設定頁 |
|---|---|
| ![Ultra 面板](docs/screenshots/screenshot-03-ultra.png) | ![設定頁](docs/screenshots/screenshot-04-settings.png) |

| Dock 特寫（停穩） | Dock 特寫（拖曳中 · 覆蓋一半） |
|---|---|
| ![Dock 停穩](docs/screenshots/screenshot-05-dock.png) | ![Dock 覆蓋](docs/screenshots/screenshot-06-dock-cover.png) |

## 核心特性

### 玻璃 Dock（頂欄導覽）

| 能力 | 說明 |
|---|---|
| 玻璃膠囊 | 頂欄內嵌半透明玻璃長條，圓角膠囊，帶描邊、頂部高光與冷色投影 |
| 三層滑塊 | 漸層底 + 頂部高光 + 細描邊 + 冷色投影，能透出底色 |
| 逐像素覆蓋高亮 | 滑塊蓋住哪一段文字/圖示，哪一段才變深色；不是整項提前變色 |
| 點擊切換 | 點任意項切到對應頁面 |
| 拖曳跟手 | 按住滑塊左右拖曳，滑塊中心跟隨滑鼠 |
| 放開吸附 | 放開吸附到最近項並切頁；拖出 Dock 兩端也有效，不會回彈 |
| 失敗回退 | 初始化全程 `Try`，任何一步失敗自動退回原生導覽，不閃退、不留白 |
| 頁面同步 | 透過返回鍵或其他方式切頁時，滑塊自動同步 |

實作要點：每個導覽項疊兩層（白字 + 深色字），深色層用**滑塊的矩形當裁剪遮罩**，
每幀跟隨滑塊位置更新；文字層壓在滑塊之上，所以覆蓋區變深色、非覆蓋區保持白字。

### Ultra 面板

- 六邊形戰力雷達 + 資料帶（版本 / 模組 / Java / 評分）
- 四路網路體檢（Cloudflare / Modrinth / Mojang / BMCLAPI）
- 下載加速（執行緒 / 來源 / 限速）
- 主題切換、啟動器代理、帳號、個性化背景
- 雜魚語面板層（可逆、可持久化）

### 全域視覺

- 卡片：圓角 12、極淡縱向漸層、1px 描邊、依父容器下標錯峰淡入
- 清單列：列高 70、圖示 54 圓角 10、內縮 hover 膠囊
- 按鈕 / 輸入 / 下拉 / 捲軸：圓角 7 / 6 / 8 / 4
- 動畫令牌：六檔時長 + 三套緩動

## 系統需求

| 項目 | 需求 |
|---|---|
| 系統 | Windows 10 / 11（x64） |
| 執行環境 | .NET Framework 4.8（Win10/11 內建） |
| 建置 | Visual Studio 2022/2026（.NET 桌面開發）+ .NET SDK |

## 下載

前往 [Releases](../../releases) 下載 `PCL-Ultra-<版本>.zip`，解壓後執行 `PCL Ultra.exe`。

## 從原始碼建置

```powershell
# 1. 還原 PCLCS 相依性
dotnet restore PCLCS\PCLCS.csproj

# 2. 用 MSBuild 編譯主專案
msbuild "Plain Craft Launcher 2\Plain Craft Launcher 2.vbproj" -p:Configuration=Release

# 3. 產物
# "Plain Craft Launcher 2\bin\PCL Ultra.exe"
```

> `MeloongCore` 是子模組（見 `.gitmodules`），本儲存庫已包含其原始碼；
> 若要單獨更新請複製 https://github.com/Meloong-Git/MeloongCore 。

## 專案結構

```
├─ Plain Craft Launcher 2/     # 主專案（VB.NET / WPF）
│  ├─ Controls/                # 自訂控制項（含 UltraDock.vb）
│  ├─ Pages/                   # 頁面
│  ├─ Modules/                 # 模組（含 ModUltra*.vb）
│  └─ ...
├─ PCLCS/                      # C# 輔助函式庫
├─ MeloongCore/                # 上游共用函式庫
├─ patches/                    # 上游版本補丁
└─ docs/screenshots/           # 截圖
```

## 技術說明

- **圖示**：系統 `Segoe Fluent Icons`（回退 `Segoe MDL2 Assets`）向量字形，不手寫 Path。
- **關於 ModernWpf**：其實測 `SymbolIcon` 底層就是上述系統圖示字型；引入 7.5MB dll 並合併
  資源字典會接管全應用程式控制項樣式，風險大於效益。因此只採「系統圖示字型 + Fluent 緩動曲線」，
  不引執行環境相依。
- **為何容器自繪**：現有 UI 函式庫都無法提供「48px 頂欄內嵌膠囊」形態——HandyControl 無分段控制項，
  Wpf.Ui 要求 net6+，ModernWpf 的 NavigationView 是側欄級。

## 已知限制

- 深色主題未提供（需重建語意色板）
- 逐頁版面重排未全部完成
- 帳號管理器為檢視層級，未做增刪改與實例綁定
- 微軟登入需自備 Client ID，CurseForge 需自備 API Key（上游開源建置的固有限制）
- 設定裡的「功能隱藏」開關不會隱藏 Dock 項（預設關閉，不影響使用）

## 社群與回饋

- Telegram 群組：https://t.me/Huijui123
- Telegram 頻道：https://t.me/HuiJuiSU
- QQ 群（內測回饋 213 班）：https://qm.qq.com/q/iEtfx0tE9W
- GitHub Issues：[回報問題](../../issues)

## 語言

- [简体中文](README.md)
- [English](README.en.md)
- [日本語](README.ja.md)
- [繁體中文](README.zh-TW.md)
- [Русский](README.ru.md)

## 來源與授權

- 上游：[Meloong-Git/PCL](https://github.com/Meloong-Git/PCL)（含 [LICENCE](LICENCE)）
- 相依：[Meloong-Git/MeloongCore](https://github.com/Meloong-Git/MeloongCore)
- 圖示字型：`Segoe Fluent Icons` / `Segoe MDL2 Assets`（Windows 系統字型）
- 本分支維護：[HuiJui-forge](https://github.com/HuiJui-forge)

本專案遵循上游授權條款（見 [LICENCE](LICENCE)）。PCL 版權歸原作者所有。
