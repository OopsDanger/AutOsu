using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Autosu.Core.Signing;

namespace Autosu.Desktop;

internal static class ReleaseIntegrity
{
	internal static ReleaseState Inspect(string executablePath, string? signaturePath = null, byte[]? publicKeyDer = null, string? expectedBuild = null)
	{
		try
		{
			if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
			{
				return new ReleaseState(ReleaseTrust.Unavailable, "找不到程序文件。", null, null);
			}
			string text = signaturePath ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executablePath)) ?? ".", "Autosu.exe.sig.json");
			if (!File.Exists(text))
			{
				return new ReleaseState(ReleaseTrust.MissingSignature, "未找到官方签名文件。", null, null);
			}
			ReleaseSignatureRecord releaseSignatureRecord = ReleaseManifest.Read(text);
			if ((object)releaseSignatureRecord == null)
			{
				return new ReleaseState(ReleaseTrust.Altered, "签名文件损坏或格式不受支持。", null, null);
			}
			if (!string.Equals(releaseSignatureRecord.Author, "危险人物", StringComparison.Ordinal))
			{
				return new ReleaseState(ReleaseTrust.Altered, "签名记录的作者不是官方作者。", releaseSignatureRecord.Build, Prefix(releaseSignatureRecord.ExeSha256));
			}
			if (!string.Equals(releaseSignatureRecord.Version, AppVersion.Number, StringComparison.Ordinal))
			{
				return new ReleaseState(ReleaseTrust.Altered, "签名记录版本与本程序不一致。", releaseSignatureRecord.Build, Prefix(releaseSignatureRecord.ExeSha256));
			}
			if (expectedBuild != null && !string.Equals(releaseSignatureRecord.Build, expectedBuild, StringComparison.Ordinal))
			{
				return new ReleaseState(ReleaseTrust.Altered, "签名记录的构建号与本程序不一致。", releaseSignatureRecord.Build, Prefix(releaseSignatureRecord.ExeSha256));
			}
			string text2 = ReleaseManifest.Validate(releaseSignatureRecord, executablePath, publicKeyDer ?? ReleaseIdentity.PublicKeyDer());
			return (text2.Length == 0) ? new ReleaseState(ReleaseTrust.Official, "官方私钥签名有效。", releaseSignatureRecord.Build, Prefix(releaseSignatureRecord.ExeSha256), releaseSignatureRecord.Author) : new ReleaseState(ReleaseTrust.Altered, text2, releaseSignatureRecord.Build, Prefix(releaseSignatureRecord.ExeSha256));
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is CryptographicException) ? 1 : 0) != 0)
		{
			return new ReleaseState(ReleaseTrust.Unavailable, ex.Message, null, null);
		}
	}

	internal static Task<ReleaseState> InspectSelfAsync()
	{
		string path = Environment.ProcessPath;
		if (path != null)
		{
			return Task.Run(() => Inspect(path, null, null, ReleaseIdentity.BuildId));
		}
		return Task.FromResult(new ReleaseState(ReleaseTrust.Unavailable, "无法确定程序文件位置。", null, null));
	}

	private static string Prefix(string sha256)
	{
		if (sha256.Length < 16)
		{
			return sha256;
		}
		return sha256.Substring(0, 16);
	}
}
