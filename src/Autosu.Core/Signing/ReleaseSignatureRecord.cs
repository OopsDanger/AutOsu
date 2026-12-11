namespace Autosu.Core.Signing;

public sealed record ReleaseSignatureRecord(string Schema, string Author, string Version, string Build, string Algorithm, string ExeFile, long ExeSize, string ExeSha256, string Signature, string KeyFingerprint, string IssuedAt);
