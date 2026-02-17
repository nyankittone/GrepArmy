// TODO: Implement a grep clone in C#, with minimal prior knowledge to this language.
// It should look for matching regex patterns in at least one file (maybe more! :3), use any flavor
// of regex I want, and have support for some basic flags (exact string match, -i, --help, -v, -o,
// -R)

// TODO: Implement -i, --help, -v, -o, -R

using System;
using IO = System.IO;
using RE = System.Text.RegularExpressions;
using Coll = System.Collections.Generic;
using Txt = System.Text;
namespace GrepThing;

interface IPrefixHighlight {
    string Highlight(string input);
}

class HighlightCycle : IPrefixHighlight {
    private readonly string[] highlights;
    private int i = 0;

    public HighlightCycle(string[] highlights) {
        if(highlights.Length == 0) {
            throw new Exception("No length!!!");
        }

        this.highlights = highlights;
    }

    public string Highlight(string input) {
        string returned = highlights[i] + input + "\x1b[m";
        i = (i + 1) % highlights.Length;
        return returned;
    }
}

class NoHighlight : IPrefixHighlight {
    public string Highlight(string input) {
        return input;
    }
}

class Grepper {
    readonly RE.Regex regex;
    private IPrefixHighlight prefixHighlighter;
    private Txt.StringBuilder lineBuffer;
    private Action<string, RE.MatchCollection, Txt.StringBuilder> matchHighlighter;

    public Grepper(string pattern, RE.RegexOptions options) {
        regex = new RE.Regex(pattern, options);
        lineBuffer = new Txt.StringBuilder(512);

        if(Console.IsOutputRedirected) {
            prefixHighlighter = new NoHighlight();
            matchHighlighter = NoFormatMatches;
            return;
        }

        prefixHighlighter = new HighlightCycle (
            ["\x1b[33m", "\x1b[32m", "\x1b[36m", "\x1b[34m", "\x1b[35m"]
        );
        matchHighlighter = FormatMatches;
    }

    private void NoFormatMatches(string line, RE.MatchCollection _, Txt.StringBuilder output) {
        output.Append(line);
    }

    private void FormatMatches(string line, RE.MatchCollection matches, Txt.StringBuilder output) {
        // Assuming the matching zones will never overlap. This may be a bug, but I don't know yet.
        // I didn't feel like using AppendFormat, teehee :3
        int lastIndex = 0;
        foreach(RE.Match match in matches) {
            output.Append(line[lastIndex..match.Index]);
            output.Append("\x1b[1;91m");
            output.Append(line[match.Index..(match.Index + match.Value.Length)]);
            output.Append("\x1b[m");
            lastIndex = match.Index + match.Value.Length;
        }

        output.Append(line[lastIndex..]);
    }

    // TODO: Don't use bool here, use an enum with a more descriptive name
    // TODO: Pass in logic for how to handle printing the main matched line.
    private bool Grep(IO.StreamReader stream, string? resourceName, string? initPrefix) {
        string? prefix = null;

        try {
            string? line = null;
            while((line = stream.ReadLine()) != null) {
                RE.MatchCollection matches = regex.Matches(line);
                if(matches.Count > 0) {
                    lineBuffer.Clear();
                    lineBuffer.Append(initPrefix == null ? // TODO: Make this more effifient or
                                                           // smthn
                        ""
                        : prefix == null ?
                        (prefix = $"{prefixHighlighter.Highlight(initPrefix)}:")!
                        : prefix!);
                    matchHighlighter(line, matches, lineBuffer);
                    Console.WriteLine("{0}", lineBuffer);
                }
            }
        } catch(Exception e) {
            Console.Error.WriteLine (
                "\x1b[1;93mwarn:\x1b[m failed to read {0}: {1}",
                resourceName == null ? "stream" : resourceName,
                e
            );

            return false;
        }

        return true;
    }

    public bool GrepOne(IO.StreamReader stream) {
        return Grep(stream, null, null);
    }

    public bool GrepOne(IO.StreamReader stream, string? resourceName) {
        return Grep(stream, resourceName, null);
    }

    public int GrepMany(Coll.IEnumerable<(IO.StreamReader, string?)> streams) {
        int failed = 0;

        // TODO: Look into if using closures in the way I am right here has any negative aspects to
        // performance within C#.
        foreach((IO.StreamReader stream, string? name) in streams) {
            if(!Grep(stream, name, name)) {
                failed++;
            }
        }

        return failed;
    }

    public int GrepMany(Coll.IEnumerable<IO.StreamReader> streams) {
        return GrepMany(streams.Select(stream => (stream, (string?)"<unknown>")));
    }
}

struct Args {
    public bool Help {get; } = false;
    public bool CaseSensitive {get; } = true;
    public bool Invert {get; } = false;
    public bool OnlyMatches {get; } = true;
    public bool Recursive {get; } = false;
    public string? Pattern {get; } = null;
    public string[]? Resources {get ;} = null;

    public Args(string[] args) {
        try {
            Pattern = args[0];
            Resources = args[1..];
        } catch(IndexOutOfRangeException) {
            Console.Error.WriteLine("\x1b[1;91mfatal:\x1b[m no arguments provided!");
            Environment.Exit(1);
        }
    }

    public Grepper MakeGrepper() {
        // We need to customize a grepper based on CaseSensitive, Invert, OnlyMatches, and Pattern.
        RE.RegexOptions options = CaseSensitive ? RE.RegexOptions.None : RE.RegexOptions.IgnoreCase;
        Grepper? returned = null;
        try {
            returned = new Grepper(Pattern, options);
        } catch(ArgumentException e) {
            Console.Error.WriteLine($"\x1b[1;91mfatal:\x1b[m cannot compile \"{Pattern}\": {e.Message}");
            Environment.Exit(2);
        }

        return returned;
    }
}

class Program {
    private static Coll.IEnumerable<(IO.StreamReader, string?)> GimmeFileStreams(string[] files) {
        foreach(string file in files) {
            IO.StreamReader? stream = null; // This is sussy wussy :3
            try {
                stream = new(file);
            } catch(Exception e) {
                Console.Error.WriteLine($"warn: failed to open \"{file}\": {e.Message}");
                continue;
            }

            yield return (stream!, file);
            stream.Dispose(); // This language has RAII, yet I still need to call this... yuck.
        }
    }

    private static int GrepFromFilenames(Grepper grepper, string[] files) {
        switch(files.Length) {
            case 0: {
                IO.StreamReader reader = new(Console.OpenStandardInput());
                grepper.GrepOne(reader, "stdin");
                reader.Dispose();
            }
                break;
            case 1: {
                IO.StreamReader reader = new(files[0]);
                grepper.GrepOne(reader, files[0]);
                reader.Dispose();
            }
                break;
            default:
                grepper.GrepMany(GimmeFileStreams(files));
                break;
        }

        return 0;
    }

    static void Main(string[] args) {
        // parse command line arguments to get a list of files
        // if the list is empty, read from the stdin stream
        // else, take all the files and get the stream for them
        // If the list of streams exceed 1, configure the matcher to print an associated filename

        Args parsed = new(args);
        Grepper grepper = parsed.MakeGrepper();

        GrepFromFilenames(grepper, args[1..]);
    }
}
