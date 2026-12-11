using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Autosu.Desktop;

internal sealed class App : Application
{
	public static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNameCaseInsensitive = true
	};

	public static readonly string DataDirectory = ((Assembly.GetEntryAssembly()?.GetName().Name == "Autosu.Desktop.Tests") ? Path.Combine(AppContext.BaseDirectory, "data") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutosuDevelopment", "unified-v1517"));

	[STAThread]
	public static void Main(string[] args)
	{
		string[] args2 = args;
		if (args2.Length == 2 && args2[0] == "--lazer-index")
		{
			IndexWorkerHost.Run(args2[1]);
			return;
		}
		if (args2.Length == 3 && args2[0] == "--input-watchdog")
		{
			try
			{
				InputGuard.Watch(int.Parse(args2[1]), args2[2]);
				return;
			}
			catch
			{
				return;
			}
		}
		bool flag = args2.Length >= 2 && args2[0] == "--render";
		using Mutex mutex = new Mutex(initiallyOwned: false, "Local\\AutOsu-unified-development-" + WindowsIdentity.GetCurrent().User.Value);
		bool flag2 = flag;
		try
		{
			if (!flag)
			{
				flag2 = mutex.WaitOne(0);
			}
		}
		catch (AbandonedMutexException)
		{
			flag2 = true;
		}
		if (!flag2)
		{
			Process[] processesByName = Process.GetProcessesByName("Autosu");
			foreach (Process process in processesByName)
			{
				using (process)
				{
					if (process.Id != Environment.ProcessId && process.MainWindowHandle != 0)
					{
						Native.ShowWindow(process.MainWindowHandle, 9);
						Native.SetForegroundWindow(process.MainWindowHandle);
					}
				}
			}
			return;
		}
		using Mutex mutex2 = new Mutex(initiallyOwned: false, "Local\\AutOsu-public-" + WindowsIdentity.GetCurrent().User.Value);
		if (!AcquireInstanceLease(mutex2, flag))
		{
			mutex.ReleaseMutex();
			MessageBox.Show("已有 AutOsu 正在运行，请先关闭它，再打开这个版本。", "AutOsu");
			return;
		}
		SessionLog sessionLog = (flag ? null : new SessionLog(AppContext.BaseDirectory, DataDirectory, null, 20971520L));
		try
		{
			AppLog.Current = sessionLog;
			if (sessionLog != null)
			{
				sessionLog.FlushAsync().Wait(TimeSpan.FromSeconds(2.0));
			}
			AtomicStore.Notice = delegate(string message)
			{
				AppLog.Info("configuration", message);
			};
			AppDomain.CurrentDomain.UnhandledException += delegate(object _, UnhandledExceptionEventArgs e)
			{
				try
				{
					(Application.Current?.MainWindow as MainWindow)?.StopForFault();
				}
				finally
				{
					AppLog.Fault((e.ExceptionObject as Exception) ?? new Exception("Unhandled process failure"), "unhandled");
					sessionLog?.FlushAsync().Wait(TimeSpan.FromSeconds(2.0));
				}
			};
			TaskScheduler.UnobservedTaskException += delegate(object? _, UnobservedTaskExceptionEventArgs e)
			{
				AppLog.Fault(e.Exception, "background-task");
			};
			try
			{
				if (!flag)
				{
					Directory.CreateDirectory(DataDirectory);
				}
			}
			catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				string text = AppLog.Fault(ex2, "startup-data");
				MessageBox.Show("无法创建本机数据目录，请检查磁盘空间和用户目录权限。故障编号：" + text, "AutOsu");
				return;
			}
			App app = new App();
			// The theme ships as the original compiled BAML resource, so it is parsed
			// straight from the embedded stream instead of being resolved by pack URI.
			app.Resources.MergedDictionaries.Add(new ResourceDictionary
			{
				Source = new Uri("/Autosu;component/MacTheme.xaml", UriKind.Relative)
			});
			app.DispatcherUnhandledException += delegate(object _, DispatcherUnhandledExceptionEventArgs e)
			{
				if (app.MainWindow is MainWindow mainWindow)
				{
					mainWindow.ReportFault(e.Exception);
				}
				else
				{
					string text2 = AppLog.Fault(e.Exception, "startup-ui");
					MessageBox.Show(ResultStore.Redact(e.Exception.Message) + " 故障编号：" + text2, "AutOsu");
				}
				e.Handled = true;
			};
			bool flag3 = args2.Length >= 2 && args2[0] == "--render";
			MainWindow window;
			try
			{
				window = new MainWindow(flag3);
			}
			catch (Exception ex3)
			{
				MessageBox.Show(string.Concat(str2: AppLog.Fault(ex3, "startup-window"), str0: ResultStore.Redact(ex3.Message), str1: " 故障编号："), "AutOsu 启动失败");
				return;
			}
			if (flag3 && args2.Length >= 4)
			{
				window.Width = double.Parse(args2[2], CultureInfo.InvariantCulture);
				window.Height = double.Parse(args2[3], CultureInfo.InvariantCulture);
			}
			if (flag3)
			{
				window.Loaded += async delegate
				{
					await Task.Delay(300);
					RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96.0, 96.0, PixelFormats.Pbgra32);
					renderTargetBitmap.Render(window);
					PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder
					{
						Frames = { BitmapFrame.Create(renderTargetBitmap) }
					};
					using FileStream stream = File.Create(Path.GetFullPath(args2[1]));
					pngBitmapEncoder.Save(stream);
					window.Close();
				};
			}
			try
			{
				app.Run(window);
			}
			finally
			{
				TosuService.StopOwned();
				if (!flag)
				{
					mutex2.ReleaseMutex();
					mutex.ReleaseMutex();
				}
			}
		}
		finally
		{
			if (sessionLog != null)
			{
				((IDisposable)sessionLog).Dispose();
			}
		}
	}

	private static bool AcquireInstanceLease(Mutex mutex, bool render)
	{
		if (render)
		{
			return true;
		}
		try
		{
			return mutex.WaitOne(0);
		}
		catch (AbandonedMutexException)
		{
			return true;
		}
	}
}
