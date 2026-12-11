namespace Autosu.Desktop;

internal static class AppVersion
{
	public static string Display => "v" + typeof(App).Assembly.GetName().Version.ToString(3);

	public static string Number => typeof(App).Assembly.GetName().Version.ToString(3);
}
