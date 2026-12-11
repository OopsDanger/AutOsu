# AutOsu 交付约定（2026-12-06 起）

用户口径：**以后只交付一个 zip，取消所有加密与交付哈希验证。**

## 1. 桌面交付物

| 项 | 规则 |
| --- | --- |
| 包名 | `AutOsu-v<版本>.zip`（不带 `-win-x64`） |
| 位置 | 用户桌面 |
| 附带文件 | **无**。不再写 `.sha256`，不再带签名与公钥 |
| 包内文件数 | **20**（22 减去 `Autosu.exe.sig.json`、`Autosu.exe.pubkey.pem`） |

## 2. 不做的事

- 不签名、不生成 `sig.json` / `pubkey.pem`；
- 不生成 `.sha256`；
- 程序启动不做自身 SHA256 自检（已从代码里移除，徽标只显示「危险人物」）；
- 不引入混淆、加壳、License、机器绑定或在线校验。

## 3. 版本与文档

- 版本号在 `src/Autosu.Desktop/Properties/AssemblyInfo.cs`（Version / FileVersion / InformationalVersion / BuildId）。
- 同步三处：`使用说明.txt` 首行、`README.md`（仓库首页，同时作为包内 README）、`更新日志.txt` 顶部（更新日志不进包）。

## 4. 打包（照抄）

```powershell
$root = "<仓库根目录>"; $rel = "<输出目录>\release-v<版本>-<日期>"; $name = "AutOsu-v<版本>-win-x64"
dotnet publish "$root\src\Autosu.Desktop\Autosu.Desktop.csproj" -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:DebugType=None -p:DebugSymbols=false -p:ContinuousIntegrationBuild=true `
  "-p:PathMap=$root=/_/source" -p:BuildId=$name -o "$rel\publish" --nologo
# 组包：沿用上一版 package\AutOsu，换 exe 与三份文档，vendor\tosu 用仓库里的覆盖
python -X utf8 "<仓库根目录>\tools\make-zip-nosig.py" "$rel\package\AutOsu" "$rel\$name.zip"
```

校验只做一次内部比对（解包逐项哈希与 package 一致、启动后窗口标题为 `AutOsu`），**结果不外发**。
打包脚本随仓库一起发布（`tools\make-zip-nosig.py`），不依赖任何本机绝对路径。

## 5. 中文文件

只能用 Python `Path.write_bytes` + `utf-8-sig` 改。PowerShell 的 `Get-Content/Set-Content` 会把 UTF-8 当 ANSI 读，直接把中文写成乱码（`AssemblyInfo.cs` 已经吃过两次亏）。
