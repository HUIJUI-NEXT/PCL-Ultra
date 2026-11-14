# 贡献指南 / Contributing

感谢你愿意帮 PCL Ultra 变得更好。

## 提交前

1. 先搜索 [Issues](../../issues)，避免重复。
2. 大改动请先开 Issue 讨论，不要直接甩一个大 PR。
3. 一个 PR 只做一件事（修一个 bug / 加一个特性）。

## 开发环境

- Visual Studio 2022/2026，.NET 桌面开发工作负载
- .NET SDK（用于 `PCLCS` 还原）

```powershell
dotnet restore PCLCS\PCLCS.csproj
msbuild "Plain Craft Launcher 2\Plain Craft Launcher 2.vbproj" -p:Configuration=Release
```

## 代码约定

- 语言：VB.NET（主工程）/ C#（辅助库），保持与现有代码风格一致
- **不要引入新的第三方 UI 依赖**（理由见 README「技术说明」）
- 新增控件请放在 `Plain Craft Launcher 2\Controls\`
- 新增模块请放在 `Plain Craft Launcher 2\Modules\`
- 中文注释即可；用户可见文案保持中文
- 不要提交 `bin/`、`obj/`、`.minecraft/`、`PCL/` 等运行产物

## 提交信息

用一句话说清「改了什么」，例如：

```
fix: 拖动到 Dock 两端松手不再回弹
feat: 新增逐像素覆盖高亮
docs: 五语言 README
```

## 测试

提交前请至少：

1. `Release` 配置编译通过（`EXIT 0`）
2. 启动一次，确认日志无 `Warn` / `Error`
3. 顶栏 Dock 的点击、拖动、两端吸附都试一遍

## 许可

提交代码即表示同意以本仓库的许可证（见 [LICENCE](LICENCE)）发布你的贡献。

---

# Contributing (English)

- Search existing issues first; discuss large changes in an issue before opening a PR.
- One PR = one thing.
- Keep VB.NET/C# style consistent; **do not add new third-party UI dependencies**.
- Avoid committing `bin/`, `obj/`, `.minecraft/`, `PCL/`.
- Verify: Release build passes, app starts without warnings, dock click/drag/edge-snap work.
