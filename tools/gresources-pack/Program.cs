using System;
using System.Collections.Generic;
using System.IO;
using System.Resources;

// Packs recovered WPF resources into an "<assembly>.g.resources" container.
// Usage: Pack <output.resources> <entryName>=<file> [<entryName>=<file> ...]
// Entries must be written as streams (byte[] entries break WPF's GetStream), and
// the streams have to stay open until Generate() runs.
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("usage: Pack <output.resources> <entry=file> [...]");
            return 2;
        }
        var open = new List<MemoryStream>();
        try
        {
            using var writer = new ResourceWriter(args[0]);
            for (int i = 1; i < args.Length; i++)
            {
                int split = args[i].IndexOf('=');
                if (split <= 0)
                {
                    Console.Error.WriteLine($"bad pair: {args[i]}");
                    return 2;
                }
                string name = args[i][..split];
                string file = args[i][(split + 1)..];
                byte[] bytes = File.ReadAllBytes(file);
                var stream = new MemoryStream(bytes);
                open.Add(stream);
                writer.AddResource(name, stream);
                Console.WriteLine($"packed {name} <- {file} ({bytes.Length:N0} bytes)");
            }
            writer.Generate();
        }
        finally
        {
            foreach (var stream in open) stream.Dispose();
        }
        Console.WriteLine($"written {args[0]} ({new FileInfo(args[0]).Length:N0} bytes)");
        return 0;
    }
}
