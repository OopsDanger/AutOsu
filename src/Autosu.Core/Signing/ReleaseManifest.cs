using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Autosu.Core.Signing;

public static class ReleaseManifest
{
	public const string Schema = "autosu-release-signature/1";

	public const string PayloadHeader = "AUTOSU-RELEASE-MANIFEST/1";

	public const string Algorithm = "ECDSA-P256-SHA256-P1363";

	private const int MaximumSignatureFileBytes = 65536;

	private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		WriteIndented = true
	};

	private static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
	{
		PropertyNameCaseInsensitive = true
	};

	public static byte[] Payload(string author, string version, string build, string exeSha256)
	{
		return Encoding.UTF8.GetBytes($"{"AUTOSU-RELEASE-MANIFEST/1"}\n{author}\n{version}\n{build}\n{exeSha256.ToUpperInvariant()}\n");
	}

	public static string Sha256File(string path)
	{
		using FileStream source = File.OpenRead(path);
		return Convert.ToHexString(SHA256.HashData(source));
	}

	public static string Fingerprint(byte[] subjectPublicKeyInfo)
	{
		byte[] array = SHA256.HashData(subjectPublicKeyInfo);
		StringBuilder stringBuilder = new StringBuilder(19);
		for (int i = 0; i < 8; i++)
		{
			if (i > 0 && i % 2 == 0)
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append(array[i].ToString("X2"));
		}
		return stringBuilder.ToString();
	}

	public static ReleaseSignatureRecord Sign(string exePath, string privateKeyPem, string author, string version, string build, DateTimeOffset issuedAt)
	{
		using ECDsa eCDsa = ECDsa.Create();
		eCDsa.ImportFromPem(privateKeyPem);
		FileInfo fileInfo = new FileInfo(exePath);
		if (!fileInfo.Exists)
		{
			throw new FileNotFoundException("找不到待签名文件。", exePath);
		}
		string exeSha = Sha256File(exePath);
		byte[] inArray = eCDsa.SignData(Payload(author, version, build, exeSha), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
		return new ReleaseSignatureRecord("autosu-release-signature/1", author, version, build, "ECDSA-P256-SHA256-P1363", fileInfo.Name, fileInfo.Length, exeSha, Convert.ToBase64String(inArray), Fingerprint(eCDsa.ExportSubjectPublicKeyInfo()), issuedAt.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ"));
	}

	public static void Write(string signaturePath, ReleaseSignatureRecord record)
	{
		using FileStream stream = new FileStream(signaturePath, FileMode.Create, FileAccess.Write, FileShare.None);
		using StreamWriter streamWriter = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		streamWriter.Write(JsonSerializer.Serialize(record, WriteOptions));
		streamWriter.Write('\n');
		streamWriter.Flush();
	}

	public static ReleaseSignatureRecord? Read(string signaturePath)
	{
		try
		{
			FileInfo fileInfo = new FileInfo(signaturePath);
			bool flag = !fileInfo.Exists;
			if (!flag)
			{
				long length = fileInfo.Length;
				bool flag2 = ((length <= 0 || length > 65536) ? true : false);
				flag = flag2;
			}
			if (flag)
			{
				return null;
			}
			return JsonSerializer.Deserialize<ReleaseSignatureRecord>(File.ReadAllText(signaturePath, Encoding.UTF8), ReadOptions);
		}
		catch (Exception ex) when (((ex is IOException || ex is JsonException || ex is UnauthorizedAccessException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	public static string Validate(ReleaseSignatureRecord record, string exePath, byte[] subjectPublicKeyInfo)
	{
		if (!string.Equals(record.Schema, "autosu-release-signature/1", StringComparison.Ordinal))
		{
			return "签名记录格式版本不受支持。";
		}
		if (!string.Equals(record.Algorithm, "ECDSA-P256-SHA256-P1363", StringComparison.Ordinal))
		{
			return "签名算法不受支持。";
		}
		FileInfo fileInfo = new FileInfo(exePath);
		if (!fileInfo.Exists)
		{
			return "找不到程序文件。";
		}
		if (record.ExeSize != fileInfo.Length)
		{
			return "程序文件大小与签名记录不一致。";
		}
		string b;
		try
		{
			b = Sha256File(exePath);
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			return "无法读取程序文件：" + ex.Message;
		}
		if (!string.Equals(record.ExeSha256, b, StringComparison.OrdinalIgnoreCase))
		{
			return "程序文件内容与签名记录不一致。";
		}
		if (!string.Equals(record.KeyFingerprint, Fingerprint(subjectPublicKeyInfo), StringComparison.OrdinalIgnoreCase))
		{
			return "签名密钥与本程序的官方公钥不一致。";
		}
		byte[] signature;
		try
		{
			signature = Convert.FromBase64String(record.Signature);
		}
		catch (FormatException)
		{
			return "签名数据无法解码。";
		}
		using ECDsa eCDsa = ECDsa.Create();
		try
		{
			eCDsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out var _);
		}
		catch (CryptographicException)
		{
			return "官方公钥无法载入。";
		}
		bool flag;
		try
		{
			flag = eCDsa.VerifyData(Payload(record.Author, record.Version, record.Build, record.ExeSha256), signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
		}
		catch (CryptographicException)
		{
			return "签名验证失败。";
		}
		return flag ? "" : "签名验证失败：该文件不是由官方私钥签署的。";
	}
}
