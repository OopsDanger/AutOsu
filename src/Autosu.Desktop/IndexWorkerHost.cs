using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text.Json;
using System.Threading.Tasks;

namespace Autosu.Desktop;

internal static class IndexWorkerHost
{
	public static void Run(string database)
	{
		try
		{
			string directory = Path.Combine(AppContext.BaseDirectory, "indexer");
			AssemblyLoadContext context = new AssemblyLoadContext("lazer-index");
			context.Resolving += delegate(AssemblyLoadContext _, AssemblyName name)
			{
				string text = Path.Combine(directory, Path.GetFileName(name.Name) + ".dll");
				return (!File.Exists(text)) ? null : context.LoadFromAssemblyPath(text);
			};
			context.ResolvingUnmanagedDll += (Assembly _, string name) => ((!(name == "realm-wrappers") && !(name == "realm-wrappers.dll")) || 1 == 0) ? 0 : NativeLibrary.Load(Path.Combine(directory, "realm-wrappers.dll"));
			if (context.LoadFromAssemblyPath(Path.Combine(directory, "Autosu.Lazer.Index.dll")).EntryPoint.Invoke(null, new object[1] { new string[1] { database } }) is Task task)
			{
				task.GetAwaiter().GetResult();
			}
		}
		catch (Exception ex)
		{
			Console.Write(JsonSerializer.Serialize(new
			{
				Schema = 1,
				Status = "index-host-failed:" + ex.GetType().Name,
				Maps = Array.Empty<object>()
			}));
			Environment.ExitCode = 1;
		}
	}
}
