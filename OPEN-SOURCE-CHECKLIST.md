# AutOsu 开源前检查表

> 生成时间：2026-12-07 · 对应版本 2.0.35

## 1. 加密/保护：**没有**

| 项 | 结论 | 证据 |
| --- | --- | --- |
| 代码加密 / 加壳 / 混淆 | 无 | 全树扫描 `Aes/Rfc2898/ProtectedData/CryptoStream/ConfuserEx/Obfuscat` 均 0 命中；`ilspycmd` 可直接反编译出可编译源码 |
| 反调试 / 反虚拟机 | 无 | 无 `IsDebuggerPresent` / `CheckRemoteDebugger` / `VirtualProtect` |
| License / 激活 / 机器绑定 | 无 | 无相关代码与配置 |
| 网络校验 / 心跳 | 无 | 只有读取器本机通信 |
| 发布签名 | **已于 2.0.30 取消** | 包内不再有 `Autosu.exe.sig.json` / `pubkey.pem`；启动也不做自身哈希（省一次 72MB 计算） |
| 硬编码密钥 | 无 | 只有作者名与 ECDSA **公钥**（公钥本身可公开，且已无调用点） |

结论：**可以直接开源，不存在"开源后加密失效"的问题。**

## 2. 已完成的默认化

- 本地状态（`%LOCALAPPDATA%\AutosuDevelopment\unified-v1517`）已整体备份到
  `artifacts\local-state-backup-20261207\`（177 个文件），随后清空；
- 重新启动生成全新默认：

| 项 | 默认值 |
| --- | --- |
| 操作方式 | 完整自动 |
| 目标准确度 | 85（随机 85~95） |
| 提前 / 延后 | 0 / 10 |
| 尾部提前 / 尾部抬起 | 0 / 0 |
| 最后按下（区间） | 0 / 0 |
| 按住 / 峰值 | 55 / 20 |
| 随机方式 / 方向 | 三角 / 延后 |
| 击打键 | 交替，Z / X，未自定义 |
| 端口 / 轮询 | 24050 / 4ms |
| 客户端 | stable |

截图：`E:\DSH\Autosu\shots\fresh-defaults.png`

## 3. 已完成的仓库卫生

| 项 | 状态 |
| --- | --- |
| `.gitignore` | 新增（bin/obj、logs、`.keys/`、`*.pem`、`*.sig.json`、`*.zip` 全部忽略） |
| 绝对路径 / 本机用户名 | 已清零（`DELIVERY-CONVENTION.md` 里的 `E:\Codex`、`E:\DSH` 改为占位符） |
| 打包脚本 | 已入仓：`tools/make-zip-nosig.py` |
| 资源打包工具 | 已入仓：`tools/gresources-pack/`（BAML→`autosu.g.resources`） |
| 私钥 / 签名文件 | 树内 0 个（私钥在本机 `.keys/`，已被 gitignore） |
| 日志 / 故障 JSON / 缓存 | 树内 0 个 |
| 读取器 / indexer | 已补进源码树（`vendor/tosu/`、`indexer/`），**本地打包不再依赖上一版发布包**；二者被 `.gitignore` 排除，仓库本身仍然精简 |
| 许可证文本 | 新增 `licenses/`（APACHE-2.0 / DOTNET-LICENSE / DOTNET-NOTICES / MONGODB-LICENSE.md），打包时直接取用 |
| 自包含验证 | 只用源码树 publish + 组装 + 打包 → 20 个文件、114,803,789 字节，`Autosu.exe` SHA256 `C8580C92…661F` 与已交付包**逐字节一致**；解压后可直接运行 |

## 4. 开源前还需你拍板的 5 件事

1. **阅读器 tosu：已定案（2026-12-07，作者决定）**
   **不把二进制提交进 git。** 理由：GitHub 单文件上限 100 MiB，tosu.exe 是 97.4 MiB（能传但要吃警告），
   而一旦提交就永久占据历史，每换一版再叠 97MB，日后清理需要重写历史。

   采用的方案：
   - **终端用户**：从 Releases 下载 `AutOsu-v<版本>.zip`，解压到任意目录，双击 `Autosu.exe` 即可。
     包内自带 `vendor/tosu/`（README 与 `使用说明.txt` 第 1 条已写明"整份解压"）。
   - **构建者**：克隆后执行 `tools/fetch-tosu.ps1 -Source <已有的 vendor\tosu>`（或从 Release 解压取证），
     脚本会校验 SHA256 `1D947EF34AC629995AB88764551566315B1D2F61AD3BEEEA2E36354DB9C207C7`。
   - `vendor/tosu/` 与 `indexer/*.dll` 在 `.gitignore` 里，本地目录保留，因此本机打包不依赖历史发布包。

   发版时必须遵守的一条：**组包时用源码树的 `vendor/tosu` 覆盖**，不要沿用旧 stage
   （2.0.22/2.0.23 曾因塞了 2026-10-17 的旧 tosu 导致"读不到游戏"）。

2. **`Autosu.Lazer.Index` 没有源码**
   `indexer/*.dll` 是编译产物（读 lazer 的 Realm 谱面库），源码在本轮里没能恢复。
   开源后别人无法从零构建完整的包。要么重写这个项目（约 1~2 天），要么在 README 里明确标注
   "此处为预编译二进制，源码待补"。

3. **主题只有编译后的 BAML**
   `mactheme.baml` + `autosu.g.resources` 是编译产物，原始 `.xaml` 已随源码树丢失。
   能改样式（改 BAML 或用工具重建），但可读性差；长期应在公开前重建 `.xaml`。

4. **版权标语自相矛盾**
   **已完成（2.0.36）**：`ReleaseIdentity.Copyright`、`Directory.Build.props` 的 `Copyright` 与
   `DistributionPolicy` 已全部改为 `© 2026 危险人物 · Apache-2.0`。

5. **协议声明写清**
   仓库根有 `APACHE-2.0.txt`（本项目），但 `vendor/tosu` 是 GPL-3.0。
   建议在 README 顶部一句话：主体 Apache-2.0；`vendor/tosu` 依 GPL-3.0 单独授权，源码见同目录 `SOURCE.zip`。

## 5. 建议的开源顺序

1. 补 `tools/fetch-tosu.ps1` + README 的"获取读取器"一节；
2. 改版权标语 → 出 2.0.36 并重新打包；
3. 重建 `mactheme.xaml`（可选，但对外观贡献者友好）；
4. 补 indexer 源码或明确标注；
5. `git init` → 首次提交（`.gitignore` 已就位，注意别 `git add -f` 大文件）。
