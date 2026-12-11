# AutOsu

给 osu!standard 用的自动游玩工具（Windows 10/11 x64，C# / .NET 8 / WPF）。
队列播放：可以全自动，也可以只接管一半——**只移动**或**只按键**。

![版本](https://img.shields.io/badge/版本-2.0.35-4a9fd8) ![平台](https://img.shields.io/badge/平台-Windows%20x64-4a9fd8)

## 下载即用

到 [Releases](https://github.com/OopsDanger/AutOsu/releases) 下载 `AutOsu-v<版本>.zip`：

1. **整份解压**（不要只把 `Autosu.exe` 拖出来，旁边还要 `vendor/`、`indexer/` 等）。
2. 自己先打开 osu!，进入单人选歌界面。
3. 打开 `Autosu.exe` →「游戏连接」点「检查连接」→ 回「谱面与队列」加谱面 →「运行队列」。

快捷键：`F12` 停止 · `F9` 曲间暂停 · `Del` 显示/隐藏悬浮层。

> 发布包自带读取器 `vendor/tosu/`（约 97MB），不需要额外下载任何东西。

## 能做什么

- **三种操作方式**：完整自动（光标+按键）/ 仅移动 / 仅按键。
- **仅按键**：提前与延后可以分别设定，支持随机延迟窗口、三角/均匀分布、滑条尾部提前或延迟抬起、按住时长、迟到兜底区间（左=最早、右=最晚）。
- **准确度**：固定目标，或每首在区间内随机抽一次；可开动态目标。
- **每个谱面单独设 Mods**，队列里可勾选跳过、回读成绩。

## 从源码构建

需要 .NET SDK 8。

```powershell
# 1. 取读取器（仓库不含 97MB 的二进制）
pwsh -File tools/fetch-tosu.ps1 -Source <已有的 vendor\tosu 目录>

# 2. 构建
dotnet build src/Autosu.Desktop/Autosu.Desktop.csproj -c Release

# 3. 运行：把 vendor\tosu 放到 exe 旁边
```

发布单文件（自带运行时）：

```powershell
dotnet publish src/Autosu.Desktop/Autosu.Desktop.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false `
  -p:ContinuousIntegrationBuild=true "-p:PathMap=<repo>=/_/source" `
  -p:BuildId=AutOsu-v<版本>-win-x64 -o publish
```

## 目录结构

```
src/Autosu.Core/       规划、时钟、协议、仅按键判定（无 UI 依赖）
src/Autosu.Desktop/    WPF 界面、输入、播放循环、队列执行
vendor/tosu/           改版 tosu 读取器（GPL-3.0，二进制不入库）
indexer/               谱面库索引（预编译，源码待补）
tools/                 取读取器、打包、资源打包工具
licenses/              第三方许可文本
```

## 行为检查

```powershell
dotnet run -c Release --project <验证工具目录>
# 期望：PASS delay walls: 590 checks
```

覆盖：控制方式与 Mod 互斥、Mods 解析、提前/延后落点、最后一颗注、按住时长、滑条尾部、迟到兜底区间、
转盘、击打键、随机分布形状（单峰 / 顶点位置 / 不回升）。

## 限制

- lazer 只支持 `2026.1117.0` 的原生 standard 谱面；osu!stable 支持 standard。
- 游戏画面需要 16:9，最高 4K；其他比例会在开打前被拦下。
- 准确度是**目标**，不保证结果；不同设备、输入方式与独占全屏仍可能需要排查。
- 用软件控光标或仅按键时：关掉 Raw Input，灵敏度设为 1；软件移动期间别碰数位板。
- **仅供离线单人使用**，不要用于多人、排位或成绩提交。

## 许可

- 本项目主体：**Apache-2.0**，见 [LICENSE](LICENSE)。
- `vendor/tosu/`：改版 [tosu](https://github.com/tosuapp/tosu)，**GPL-3.0**，对应源码见同目录 `SOURCE.zip`，
  修改说明见 `MODIFICATIONS.md`。分发时这两份必须一起提供。
- 第三方组件许可见 [THIRD_PARTY-PUBLIC.md](THIRD_PARTY-PUBLIC.md) 与 `licenses/`。

## English

A queue-based autoplay helper for osu!standard on Windows (lazer 2026.1117.0 native standard maps, and osu!stable standard).
Download the zip from Releases, extract it whole, and run `Autosu.exe`. Offline single-player use only; accuracy settings are goals, not guarantees.
Body of the project is Apache-2.0; `vendor/tosu/` is GPL-3.0 with its source shipped alongside.
