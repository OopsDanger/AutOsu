using System;
using System.Linq;
using System.Reflection;
using Autosu.Core.Signing;

namespace Autosu.Desktop;

internal static class ReleaseIdentity
{
	internal const string Author = "危险人物";

	internal const string Copyright = "© 2026 危险人物 · Apache-2.0";

	internal const string SignatureFileName = "Autosu.exe.sig.json";

	internal const string PublicKeySpki = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAErqqk79epwsQ4yJ1i/tspqc+tj1pmYKpL2FwD/gsiPePXVc642bwCq0tgUfZuXrOXBHy3MG3sLJ9vpRiX8eCigQ==";

	private static readonly Lazy<byte[]> Der = new Lazy<byte[]>(() => Convert.FromBase64String("MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAErqqk79epwsQ4yJ1i/tspqc+tj1pmYKpL2FwD/gsiPePXVc642bwCq0tgUfZuXrOXBHy3MG3sLJ9vpRiX8eCigQ=="));

	internal static string? InformationalVersion => typeof(ReleaseIdentity).Assembly.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), inherit: false).OfType<AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion;

	internal static bool IsDevelopmentBuild => (InformationalVersion ?? "").Contains("-dev", StringComparison.OrdinalIgnoreCase);

	internal static string? BuildId => typeof(ReleaseIdentity).Assembly.GetCustomAttributes(typeof(AssemblyMetadataAttribute), inherit: false).OfType<AssemblyMetadataAttribute>().FirstOrDefault((AssemblyMetadataAttribute attribute) => attribute.Key == "BuildId")?.Value;

	internal static byte[] PublicKeyDer()
	{
		return Der.Value;
	}

	internal static string Fingerprint()
	{
		return ReleaseManifest.Fingerprint(Der.Value);
	}
}
