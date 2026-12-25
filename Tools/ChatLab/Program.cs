using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rts.Chatter;

// Talks with the computer players without the game around them.
//   dotnet run -c Release -- talk [name] [--lines]
//   dotnet run -c Release -- match [minutes] [--lines] [--seed 5] [--players 8]
//   dotnet run -c Release -- bench [--file model.gguf] [--threads 2,4] [--repeat 1]
//   dotnet run -c Release -- personas [seed]
// Options: --models <folder>, --lines uses no model, --talk 1.0 talkativeness, --threads, --temp, --minp, --penalty
internal static class Program
{
    private static readonly List<string> Words = new List<string>();
    private static readonly Dictionary<string, string> Options = new Dictionary<string, string>();

    private static int Main(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--")) { Words.Add(args[i]); continue; }
            string name = args[i].Substring(2);
            bool alone = name == "lines" || name == "log" || name == "quiet" || i + 1 == args.Length;
            Options[name] = alone ? "" : args[++i];
        }
        switch (Words.FirstOrDefault())
        {
            case "talk": return Match.Talk(Words.Skip(1).FirstOrDefault(), Seed(), Players(), Model(), Talkativeness());
            case "match": return Match.Run(Words.Count > 1 ? Number(Words[1]) : 10f, Seed(), Players(), Model(), Talkativeness(), Options.ContainsKey("quiet"));
            case "bench": return Bench.Run(ModelOptions(), Get("threads", "2,4").Split(',').Select(int.Parse).ToArray(), int.Parse(Get("repeat", "1")), Seed());
            case "hold":
                // For the test of what happens to the server when this process is killed
                var model = new LocalModel(ModelOptions());
                Console.WriteLine(model.Start() ? model.ProcessId.ToString() : "failed: " + model.Error);
                Console.Out.Flush();
                System.Threading.Thread.Sleep(60000);
                return 0;
            case "classify": foreach (string line in args.Skip(1)) { Console.WriteLine($"{Understanding.Classify(line)}: {line}"); } return 0;
            case "count": Console.WriteLine(ScriptedLines.Count); return 0;
            case "personas":
                for (int f = 1; f <= 16; f++)
                {
                    var style = Rts.Ai.Personality.Create(Words.Count > 1 ? ulong.Parse(Words[1]) : Seed(), f);
                    Persona p = Persona.Create(style.Name, Seed(), style);
                    Console.WriteLine($"{p.Name,-22} {p.Character,-12} lower {p.LowerCase,-5} abbreviates {p.Abbreviates:0.0} typos {p.Typos:0.00} talkative {p.Talkative:0.0} habit '{p.Habit}'");
                }
                return 0;
            default:
                Console.WriteLine("talk [name] | match [minutes] | bench | personas. See the top of Program.cs.");
                return 1;
        }
    }

    private static string Get(string name, string otherwise) => Options.TryGetValue(name, out string value) ? value : otherwise;
    private static float Number(string text) => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
    private static ulong Seed() => ulong.Parse(Get("seed", "5"));
    private static int Players() => int.Parse(Get("players", "8"));
    private static float Talkativeness() => Number(Get("talk", "1"));

    public static LocalModel.Options ModelOptions() => new LocalModel.Options
    {
        Folder = Get("models", FindModels()),
        ModelFile = Get("file", null),
        Threads = int.Parse(Get("threads", "3").Split(',')[0]),
        LogFile = Options.ContainsKey("log") ? "llama.log" : null,
        Temperature = Number(Get("temp", "0.7")), MinP = Number(Get("minp", "0.08")), RepeatPenalty = Number(Get("penalty", "1.05"))
    };

    private static IChatModel Model() => Options.ContainsKey("lines") ? null : new LocalModel(ModelOptions());

    /// <summary>"Models" in this folder or in one above it.</summary>
    private static string FindModels()
    {
        for (var at = new DirectoryInfo(Directory.GetCurrentDirectory()); at != null; at = at.Parent)
        {
            if (File.Exists(Path.Combine(at.FullName, "RTS.sln")) || Directory.Exists(Path.Combine(at.FullName, "Assets"))) { return Path.Combine(at.FullName, "Models"); }
        }
        return "Models";
    }
}
