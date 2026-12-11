using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Autosu.Desktop;

internal static class LazerLibrary
{
	public static async Task<LazerIndexResponse> Read(string files, CancellationToken ct)
	{
		string fullPath = Path.GetFullPath(files);
		if (!Path.GetFileName(fullPath.TrimEnd(Path.DirectorySeparatorChar)).Equals("files", StringComparison.OrdinalIgnoreCase))
		{
			throw new IOException("请选择 lazer 数据目录中的 files 文件夹。");
		}
		string item = Path.Combine(Path.GetDirectoryName(fullPath), "client.realm");
		if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "indexer", "Autosu.Lazer.Index.dll")))
		{
			throw new IOException("缺少 lazer 只读谱面索引组件，请完整解压程序。");
		}
		ProcessStartInfo processStartInfo = new ProcessStartInfo(Environment.ProcessPath)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			WorkingDirectory = AppContext.BaseDirectory,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		};
		if (string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath), "dotnet", StringComparison.OrdinalIgnoreCase))
		{
			processStartInfo.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
		}
		processStartInfo.ArgumentList.Add("--lazer-index");
		processStartInfo.ArgumentList.Add(item);
		using Process process = Process.Start(processStartInfo) ?? throw new IOException("lazer 只读索引进程未启动。");
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
		timeout.CancelAfter(60000);
		try
		{
			Task<string> output = process.StandardOutput.ReadToEndAsync(timeout.Token);
			Task<string> error = process.StandardError.ReadToEndAsync(timeout.Token);
			await process.WaitForExitAsync(timeout.Token);
			string text = await output;
			await error;
			if (text.Length > 40000000)
			{
				throw new IOException("lazer 索引输出超过容量。");
			}
			if (string.IsNullOrWhiteSpace(text))
			{
				throw new IOException("lazer 只读索引进程无响应（index-worker-empty，退出码 " + process.ExitCode + "）；原数据库未修改。");
			}
			LazerIndexResponse lazerIndexResponse;
			try
			{
				lazerIndexResponse = JsonSerializer.Deserialize<LazerIndexResponse>(text) ?? throw new IOException("lazer 索引响应无效。");
			}
			catch (JsonException innerException)
			{
				throw new IOException("lazer 索引响应格式无效；请检查组件版本，原数据库未修改。", innerException);
			}
			if (process.ExitCode != 0 || lazerIndexResponse.Schema != 1 || lazerIndexResponse.Status != "ok")
			{
				throw new IOException("lazer 谱面数据库读取失败；原数据库未修改。" + lazerIndexResponse.Status);
			}
			return lazerIndexResponse;
		}
		finally
		{
			if (!process.HasExited)
			{
				process.Kill();
			}
		}
	}

	public static string FilePath(string files, LazerIndexRow row)
	{
		string text = row.Sha256.ToLowerInvariant();
		if (text.Length != 64 || text.Any((char c) => !Uri.IsHexDigit(c)))
		{
			throw new InvalidDataException("无效的 lazer 谱面存储哈希。");
		}
		return Path.Combine(files, text.Substring(0, 1), text.Substring(0, 2), text);
	}
}
