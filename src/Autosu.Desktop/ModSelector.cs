using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class ModSelector : StackPanel
{
	private readonly ComboBox difficulty = new ComboBox();

	private readonly ComboBox rate = new ComboBox();

	private readonly ComboBox failure = new ComboBox();

	private readonly ComboBox special = new ComboBox();

	private readonly CheckBox hd = new CheckBox
	{
		Content = "HD 隐藏"
	};

	private readonly CheckBox fl = new CheckBox
	{
		Content = "FL 手电筒"
	};

	private readonly CheckBox so = new CheckBox
	{
		Content = "SO 自动转盘"
	};

	private readonly CheckBox v2 = new CheckBox
	{
		Content = "ScoreV2"
	};

	private readonly TextBlock error = new TextBlock
	{
		Foreground = Brushes.Firebrick,
		TextWrapping = TextWrapping.Wrap
	};

	private readonly UniformGrid checks = new UniformGrid
	{
		Columns = 2
	};

	private bool loading;

	private string[] loaded = new string[1] { "NF" };

	private GameClientKind clientKind = GameClientKind.Stable;

	public string Text { get; private set; } = "";


	public event Action<string>? Changed;

	public event Action<Func<Mods, Mods>>? Patch;

	public event Action<string>? Rejected;

	public ModSelector()
	{
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = 4,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		uniformGrid.Children.Add(Group("难度", difficulty, new(string, string, string)[3]
		{
			("None", "无", "不修改难度"),
			("EZ", "EZ 简单", "缩小难度参数"),
			("HR", "HR 困难", "提高难度、垂直翻转")
		}));
		uniformGrid.Children.Add(Group("速率", rate, new(string, string, string)[4]
		{
			("None", "正常", "正常速率"),
			("HT", "HT 半速", "0.75 倍"),
			("DT", "DT 双倍速", "1.5 倍"),
			("NC", "NC 夜核", "1.5 倍并变调，包含 DT")
		}));
		uniformGrid.Children.Add(Group("失败", failure, new(string, string, string)[4]
		{
			("None", "正常", "正常失败条件"),
			("NF", "NF 防失败", "失误不会导致失败"),
			("SD", "SD 猝死", "断连失败"),
			("PF", "PF 完美", "非 300 重来，包含 SD")
		}));
		uniformGrid.Children.Add(Group("练习与观看", special, new(string, string, string)[5]
		{
			("None", "无", "使用软件人手或机械模式"),
			("AP", "AP 自动瞄准", "游戏移动光标，你负责击打"),
			("RX", "RX 自动击打", "你移动光标，游戏负责击打"),
			("AT", "AT 自动播放", "游戏接管，正常结束后继续队列"),
			("CM", "CM 影院模式", "观看背景与故事板，正常结束后继续队列")
		}));
		base.Children.Add(uniformGrid);
		CheckBox[] array = new CheckBox[4] { hd, fl, so, v2 };
		foreach (CheckBox c in array)
		{
			c.FontSize = 11.0;
			c.Margin = new Thickness(0.0, 1.0, 8.0, 1.0);
			checks.Children.Add(c);
			c.IsThreeState = false;
			c.Checked += delegate
			{
				Toggle(c);
			};
			c.Unchecked += delegate
			{
				Toggle(c);
			};
		}
		hd.ToolTip = "物件提前淡出";
		fl.ToolTip = "只显示光标附近区域";
		so.ToolTip = "客户端自动完成转盘";
		v2.ToolTip = "使用 ScoreV2，包括滑条头准确度判定";
		base.Children.Add(checks);
		error.FontSize = 11.0;
		error.MaxHeight = 17.0;
		error.TextWrapping = TextWrapping.NoWrap;
		error.TextTrimming = TextTrimming.CharacterEllipsis;
		error.SetBinding(FrameworkElement.ToolTipProperty, new Binding("Text")
		{
			Source = error
		});
		Style style = new Style(typeof(TextBlock));
		Trigger trigger = new Trigger
		{
			Property = TextBlock.TextProperty,
			Value = ""
		};
		trigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
		style.Triggers.Add(trigger);
		error.Style = style;
		Button button = new Button
		{
			Content = "清空 Mods",
			HorizontalAlignment = HorizontalAlignment.Left,
			FontSize = 11.0,
			MinHeight = 23.0,
			Padding = new Thickness(7.0, 2.0, 7.0, 2.0),
			Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
		};
		button.Click += delegate
		{
			RequestPatch((Mods _) => Mods.None, clear: true);
		};
		DockPanel dockPanel = new DockPanel();
		DockPanel.SetDock(button, Dock.Right);
		button.Margin = new Thickness(8.0, 3.0, 0.0, 0.0);
		dockPanel.Children.Add(button);
		error.VerticalAlignment = VerticalAlignment.Center;
		dockPanel.Children.Add(error);
		base.Children.Add(dockPanel);
		LoadText("NF");
	}

	public void SetClient(GameClientKind kind)
	{
		clientKind = kind;
		v2.IsEnabled = kind != GameClientKind.Lazer;
		v2.Content = ((kind == GameClientKind.Lazer) ? "V2 · 原生" : "ScoreV2");
		v2.ToolTip = ((kind == GameClientKind.Lazer) ? "lazer 使用原生计分；保存的 ScoreV2 偏好保留，不添加不可选的系统兼容 Mod。" : "使用 stable ScoreV2，包括滑条头准确度判定");
	}

	public void SetCompact(bool compact)
	{
		checks.Columns = (compact ? 4 : 2);
		hd.Content = (compact ? "HD" : "HD 隐藏");
		fl.Content = (compact ? "FL" : "FL 手电筒");
		so.Content = (compact ? "SO" : "SO 自动转盘");
		v2.Content = ((clientKind == GameClientKind.Lazer) ? "V2 · 原生" : (compact ? "V2" : "ScoreV2"));
	}

	private UIElement Group(string name, ComboBox box, (string Key, string Label, string Help)[] options)
	{
		ComboBox box2 = box;
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
		};
		if (name.Length > 0)
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = name,
				FontSize = 11.0,
				Margin = new Thickness(0.0, 0.0, 0.0, 3.0)
			});
		}
		foreach ((string, string, string) tuple in options)
		{
			ItemCollection items = box2.Items;
			ComboBoxItem comboBoxItem = new ComboBoxItem();
			(comboBoxItem.Tag, comboBoxItem.Content, comboBoxItem.ToolTip) = tuple;
			items.Add(comboBoxItem);
		}
		box2.FontSize = 11.0;
		box2.SelectedIndex = 0;
		AutomationProperties.SetName(box2, (name.Length > 0) ? name : "练习与观看");
		box2.SelectionChanged += delegate
		{
			if (!loading && box2.SelectedItem is ComboBoxItem comboBoxItem2)
			{
				Mods chosen = Enum.Parse<Mods>((string)comboBoxItem2.Tag);
				Mods mask = ((box2 == difficulty) ? (Mods.EZ | Mods.HR) : ((box2 == rate) ? (Mods.DT | Mods.HT | Mods.NC) : ((box2 == special) ? (Mods.RX | Mods.AT | Mods.AP | Mods.CM) : (Mods.NF | Mods.SD | Mods.PF))));
				RequestPatch((Mods value) => (value & ~mask) | chosen);
			}
		};
		stackPanel.Children.Add(box2);
		return stackPanel;
	}

	public void LoadText(string text)
	{
		loading = true;
		loaded = new string[1] { text };
		Text = text;
		error.Foreground = Brushes.Firebrick;
		try
		{
			ModSelection modSelection = ModSelection.FromMods(ModSelection.Parse(text));
			Select(difficulty, modSelection.Difficulty);
			Select(rate, modSelection.Rate);
			Select(failure, modSelection.Failure);
			Select(special, modSelection.Special);
			hd.IsChecked = modSelection.HD;
			fl.IsChecked = modSelection.FL;
			so.IsChecked = modSelection.SO;
			v2.IsChecked = modSelection.ScoreV2;
			Text = ModSelection.Format(modSelection.ToMods());
			error.Text = "";
		}
		catch (ArgumentException ex)
		{
			error.Text = $"旧配置无效：{text} · {ex.Message} 请选择有效组合或清空。";
		}
		finally
		{
			loading = false;
		}
		static void Select(ComboBox box, string key)
		{
			string key2 = key;
			box.SelectedItem = box.Items.Cast<ComboBoxItem>().Single((ComboBoxItem i) => (string)i.Tag == key2);
		}
	}

	public void LoadMany(IEnumerable<string> texts)
	{
		string[] array = texts.ToArray();
		if (array.Length == 0)
		{
			return;
		}
		LoadText(array[0]);
		loaded = array;
		try
		{
			ModSelection[] parsed = array.Select((string t) => ModSelection.FromMods(ModSelection.Parse(t))).ToArray();
			loading = true;
			if (parsed.Select((ModSelection v) => v.Difficulty).Distinct().Count() > 1)
			{
				difficulty.SelectedIndex = -1;
			}
			if (parsed.Select((ModSelection v) => v.Rate).Distinct().Count() > 1)
			{
				rate.SelectedIndex = -1;
			}
			if (parsed.Select((ModSelection v) => v.Failure).Distinct().Count() > 1)
			{
				failure.SelectedIndex = -1;
			}
			if (parsed.Select((ModSelection v) => v.Special).Distinct().Count() > 1)
			{
				special.SelectedIndex = -1;
			}
			hd.IsChecked = Mixed((ModSelection v) => v.HD);
			fl.IsChecked = Mixed((ModSelection v) => v.FL);
			so.IsChecked = Mixed((ModSelection v) => v.SO);
			v2.IsChecked = Mixed((ModSelection v) => v.ScoreV2);
			if (parsed.Distinct().Count() > 1)
			{
				error.Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93));
				error.Text = "混合项 · 仅修改触碰的选项";
			}
			bool? Mixed(Func<ModSelection, bool> get)
			{
				if (parsed.Select(get).Distinct().Count() <= 1)
				{
					return get(parsed[0]);
				}
				return null;
			}
		}
		catch (ArgumentException ex)
		{
			error.Text = "旧配置无效：" + ex.Message + "；请清空后重新选择。";
		}
		finally
		{
			loading = false;
		}
	}

	private void Toggle(CheckBox box)
	{
		if (!loading && box.IsChecked.HasValue)
		{
			Mods flag = ((box == hd) ? Mods.HD : ((box == fl) ? Mods.FL : ((box == so) ? Mods.SO : Mods.ScoreV2)));
			bool enabled = box.IsChecked.GetValueOrDefault();
			RequestPatch((Mods value) => (!enabled) ? (value & ~flag) : (value | flag));
		}
	}

	private void RequestPatch(Func<Mods, Mods> patch, bool clear = false)
	{
		Func<Mods, Mods> patch2 = patch;
		if (loading)
		{
			return;
		}
		try
		{
			string[] texts = loaded.Select((string t) => ModSelection.Format(ModRules.Normalize(patch2((!clear) ? ModSelection.Parse(t) : Mods.None)))).ToArray();
			if (this.Patch != null)
			{
				this.Patch((Mods value) => ModRules.Normalize(patch2(value)));
			}
			else
			{
				LoadMany(texts);
			}
			this.Changed?.Invoke(Text);
		}
		catch (ArgumentException ex)
		{
			string[] texts2 = loaded.ToArray();
			LoadMany(texts2);
			error.Foreground = Brushes.Firebrick;
			error.Text = ex.Message;
			this.Rejected?.Invoke(ex.Message);
		}
	}
}
