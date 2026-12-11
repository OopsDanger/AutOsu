using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Autosu.Desktop;

internal static class AtomicStore
{
	public static Action<string>? Notice;

	public static T? Read<T>(string path)
	{
		if (!File.Exists(path))
		{
			return default(T);
		}
		try
		{
			return JsonSerializer.Deserialize<T>(File.ReadAllText(path), App.JsonOptions);
		}
		catch (Exception ex) when (((ex is IOException || ex is JsonException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			AppLog.Fault(ex, "configuration-read");
			string path2 = Path.Combine(Path.GetDirectoryName(path), "backups");
			if (Directory.Exists(path2))
			{
				foreach (string item in Directory.EnumerateFiles(path2, "*-" + Path.GetFileName(path)).OrderDescending())
				{
					try
					{
						T val = JsonSerializer.Deserialize<T>(File.ReadAllText(item), App.JsonOptions);
						if (val != null)
						{
							Notice?.Invoke("配置损坏，已读取有效备份；原文件保留。");
							return val;
						}
					}
					catch (Exception ex2) when (((ex2 is IOException || ex2 is JsonException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
					{
					}
				}
			}
			Notice?.Invoke("配置无法读取；原文件保留，当前使用默认值。请检查目录权限或恢复备份。");
			return default(T);
		}
	}

	public static void Write<T>(string path, T value)
	{
		string text = JsonSerializer.Serialize(value, App.JsonOptions);
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		if (File.Exists(path) && File.ReadAllText(path) == text)
		{
			return;
		}
		string text2 = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		using (FileStream fileStream = new FileStream(text2, FileMode.CreateNew, FileAccess.Write, FileShare.None))
		{
			byte[] bytes = Encoding.UTF8.GetBytes(text);
			fileStream.Write(bytes);
			fileStream.Flush(flushToDisk: true);
		}
		JsonDocument.Parse(File.ReadAllText(text2));
		if (File.Exists(path))
		{
			string text3 = Path.Combine(Path.GetDirectoryName(path), "backups");
			Directory.CreateDirectory(text3);
			FileInfo[] array = (from p in Directory.EnumerateFiles(text3, "*-" + Path.GetFileName(path))
				select new FileInfo(p)).Take(33).ToArray();
			string destinationBackupFileName = ((array.Length < 32 && array.Sum((FileInfo f) => f.Length) + new FileInfo(path).Length <= 33554432) ? Path.Combine(text3, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + "-" + Path.GetFileName(path)) : null);
			File.Replace(text2, path, destinationBackupFileName);
		}
		else
		{
			File.Move(text2, path);
		}
	}
}
