namespace Autosu.Desktop;

internal static class ReleaseBranding
{
	internal const string OfficialSuffix = " · 请勿分发";

	internal const string DevelopmentSuffix = " · 开发版";

	internal const string UnsignedSuffix = " · 未签名";

	internal const string AlteredSuffix = " · 签名不符";

	internal const string UnknownSuffix = " · 完整性未知";

	internal static string HeaderText(ReleaseState state, bool? development = null)
	{
		// 不再校验签名：徽标只保留作者名（开发版仍标注，便于自己区分构建）。
		string text = state.Author ?? "危险人物";
		if (development ?? ReleaseIdentity.IsDevelopmentBuild)
		{
			return text + DevelopmentSuffix;
		}
		return text;
	}
}
