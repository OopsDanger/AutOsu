using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Autosu.Core;

public sealed record StarDatabase(int Version, IReadOnlyDictionary<string, double> Stars)
{
	public static StarDatabase Read(string path)
	{
		using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		using MemoryStream memoryStream = new MemoryStream();
		fileStream.CopyTo(memoryStream);
		memoryStream.Position = 0L;
		return Read(memoryStream);
	}

	public static StarDatabase Read(Stream stream)
	{
		BinaryReader r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
		try
		{
			int num = r.ReadInt32();
			if (num < 20000101 || num > 20260924)
			{
				throw new NotSupportedException($"Unsupported osu!.db version {num}.");
			}
			Skip(13);
			Str();
			int num2 = Count(2000000);
			Dictionary<string, double> dictionary = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < num2; i++)
			{
				if (num < 20191106)
				{
					r.ReadInt32();
				}
				for (int j = 0; j < 7; j++)
				{
					Str();
				}
				string text = Str();
				Str();
				Skip(15 + ((num < 20140609) ? 4 : 16) + 8);
				double? num3 = null;
				if (num >= 20140609)
				{
					for (int k = 0; k < 4; k++)
					{
						int num4 = Count(100000);
						for (int l = 0; l < num4; l++)
						{
							if (r.ReadByte() != 8)
							{
								throw new InvalidDataException("Invalid star Mod marker.");
							}
							int num5 = r.ReadInt32();
							byte num6 = r.ReadByte();
							bool flag = num >= 20250107;
							if (num6 != (flag ? 12 : 13))
							{
								throw new InvalidDataException("Invalid star value marker.");
							}
							double num7 = (flag ? ((double)r.ReadSingle()) : r.ReadDouble());
							if (k == 0 && num5 == 0 && double.IsFinite(num7) && num7 >= 0.0)
							{
								num3 = num7;
							}
						}
					}
				}
				Skip(12);
				Skip(checked(Count(1000000) * 17));
				Skip(22);
				byte num8 = r.ReadByte();
				Str();
				Str();
				Skip(2);
				Str();
				Skip(10);
				Str();
				Skip(13);
				if (num < 20140609)
				{
					Skip(2);
				}
				Skip(5);
				if (num8 == 0 && text.Length == 32 && num3.HasValue)
				{
					dictionary[text] = num3.Value;
				}
			}
			r.ReadInt32();
			if (stream.Position != stream.Length)
			{
				throw new InvalidDataException("Unexpected osu!.db trailing data.");
			}
			return new StarDatabase(num, dictionary);
		}
		finally
		{
			if (r != null)
			{
				((IDisposable)r).Dispose();
			}
		}
		int Count(int limit)
		{
			int num9 = r.ReadInt32();
			if (num9 < 0 || num9 > limit)
			{
				throw new InvalidDataException("Invalid osu!.db count.");
			}
			return num9;
		}
		void Skip(int n)
		{
			if (r.ReadBytes(n).Length != n)
			{
				throw new EndOfStreamException();
			}
		}
		string Str()
		{
			switch (r.ReadByte())
			{
			case 0:
				return "";
			default:
				throw new InvalidDataException("Invalid osu!.db string.");
			case 11:
			{
				int num10 = r.Read7BitEncodedInt();
				if (num10 < 0 || num10 > 4000000)
				{
					throw new InvalidDataException("Invalid osu!.db string length.");
				}
				byte[] array = r.ReadBytes(num10);
				if (array.Length != num10)
				{
					throw new EndOfStreamException();
				}
				return Encoding.UTF8.GetString(array);
			}
			}
		}
	}
}
