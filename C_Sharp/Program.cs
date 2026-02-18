// TODO: Implement --help, -o, -R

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

// Composition is a more sane tool for me to use here. But I want to practice inheritance, so here I
// am.
// Update: Adding overloaded versions of all the constructors I use is annoying.
struct TaggedStreamReader {
    public readonly string? Prefix {get;}
    public readonly string? Tag {get;}
    public IO.StreamReader Reader;

    // dsfghbnbnsdkgjhsdf there has to be a way to reduce boilerplate
    public TaggedStreamReader(string filename, string? prefix, string? tag) {
        Prefix = prefix;
        Tag = tag;
        Reader = new IO.StreamReader(filename);
    }

    public TaggedStreamReader(IO.Stream stream, string? prefix, string? tag) {
        Prefix = prefix;
        Tag = tag;
        Reader = new IO.StreamReader(stream);
    }

    public TaggedStreamReader(IO.StreamReader reader, string? prefix, string? tag) {
        Prefix = prefix;
        Tag = tag;
        Reader = reader;
    }
}

class Grepper {
    readonly RE.Regex regex;
    private IPrefixHighlight prefixHighlighter;
    private Txt.StringBuilder lineBuffer;
    private bool InvertMatch;
    private Action<string?, string, RE.MatchCollection> onMatch;

    public Grepper(string pattern, RE.RegexOptions options, bool invert, bool onlyMatches) {
        regex = new RE.Regex(pattern, options);
        lineBuffer = new Txt.StringBuilder(512);

        bool redirected = Console.IsOutputRedirected;
        if(redirected) {
            prefixHighlighter = new NoHighlight();
            onMatch = onlyMatches ?
                PrintOnlyMatchesUnhighlighted :
                PrintLineUnhighlighted;
        } else {
            prefixHighlighter = new HighlightCycle (
                ["\x1b[33m", "\x1b[32m", "\x1b[36m", "\x1b[34m", "\x1b[35m"]
            );
            onMatch = onlyMatches ?
                PrintOnlyMatchesHighlighted :
                PrintLineHighlighted;
        }

        InvertMatch = invert;
    }

    private void NoFormatMatches(string line, RE.MatchCollection _) {
        lineBuffer.Append(line);
    }

    private void FormatMatches(string line, RE.MatchCollection matches) {
        // Assuming the matching zones will never overlap. This may be a bug, but I don't know yet.
        // I didn't feel like using AppendFormat, teehee :3
        int lastIndex = 0;
        foreach(RE.Match match in matches) {
            lineBuffer.Append(line[lastIndex..match.Index]);
            lineBuffer.Append("\x1b[1;91m");
            lineBuffer.Append(line[match.Index..(match.Index + match.Value.Length)]);
            lineBuffer.Append("\x1b[m");
            lastIndex = match.Index + match.Value.Length;
        }

        lineBuffer.Append(line[lastIndex..]);
    }

    private void PrintLine(string? prefix, string line, RE.MatchCollection matches, Action<string, RE.MatchCollection> highlighter) {
        lineBuffer.Clear();
        lineBuffer.Append(prefix);
        highlighter(line, matches);
        Console.WriteLine("{0}", lineBuffer);
    }

    private void PrintLineHighlighted(string? prefix, string line, RE.MatchCollection matches) {
        PrintLine(prefix, line, matches, FormatMatches);
    }

    private void PrintLineUnhighlighted(string? prefix, string line, RE.MatchCollection matches) {
        PrintLine(prefix, line, matches, NoFormatMatches);
    }

    private void PrintOnlyMatchesHighlighted(string? prefix, string _, RE.MatchCollection matches) {
        foreach(RE.Match match in matches) {
            Console.WriteLine($"{prefix}\x1b[1;91m{match.Value}\x1b[m");
        }
    }

    private void PrintOnlyMatchesUnhighlighted(string? prefix, string _, RE.MatchCollection matches) {
        foreach(RE.Match match in matches) {
            Console.WriteLine($"{prefix}{match.Value}");
        }
    }

    private string GetPrefix(string? old, string? init) =>
        init == null ?
            ""
            : old == null ?
            $"{prefixHighlighter.Highlight(init)}:"!
            : old!;

    // TODO: Don't use bool here, use an enum with a more descriptive name
    // TODO: Pass in logic for how to handle printing the main matched line.
    private bool Grep(IO.StreamReader stream, string? resourceName, string? initPrefix) {
        string? prefix = null;

        try {
            string? line = null;
            while((line = stream.ReadLine()) != null) {
                RE.MatchCollection matches = regex.Matches(line);
                if((matches.Count > 0) != InvertMatch) {
                    prefix = GetPrefix(prefix, initPrefix);
                    onMatch(prefix, line, matches);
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

    public bool Grep(TaggedStreamReader reader) {
        return Grep(reader.Reader, reader.Tag, reader.Prefix);
    }
}

struct Args {
    public bool Help {get; } = false;
    public bool CaseSensitive {get; } = true;
    public bool Invert {get; } = false;
    public bool OnlyMatches {get; } = false;
    public bool Recursive {get; } = false;

    public string? Pattern {get; } = null;
    public string[] Resources {get; }

    public Args(string[] args) {
        Coll.List<string> Positional = new(args.Length);
        RE.Regex shortOptionCheck = new("^-.+$");
        RE.Regex longOptionCheck = new("^--.+$");

        // go through args to find options
        for(int i = 0; i < args.Length; i++) {
            string arg = args[i];
            // check for option, then check for short or long, and do appropriate actions based on
            // that

            if(arg == "--") {
                Positional.AddRange(args[(i + 1)..]);
                break;
            }

            if(longOptionCheck.IsMatch(arg)) {
                if(arg[2..] == "help") {
                    Help = true;
                } else {
                    throw new NotImplementedException("Handle invalid long option");
                }
            } else if(shortOptionCheck.IsMatch(arg)) {
                foreach(char option in arg[1..]) {
                    switch(option) {
                        case 'i':
                            CaseSensitive = false;
                            break;
                        case 'v':
                            Invert = true;
                            break;
                        case 'o':
                            OnlyMatches = true;
                            break;
                        default:
                            throw new NotImplementedException("handle invalid short option");
                    }
                }
            } else {
                Positional.Add(arg);
            }
        }

        try {
            Pattern = Positional[0];
            Resources = Positional[1..].ToArray();
        } catch(IndexOutOfRangeException) {
            Console.Error.WriteLine("\x1b[1;91mfatal:\x1b[m no arguments provided!");
            Environment.Exit(1);
        }
    }

    public Grepper MakeGrepper() {
        RE.RegexOptions options = CaseSensitive ? RE.RegexOptions.None : RE.RegexOptions.IgnoreCase;
        Grepper? returned = null;
        try {
            returned = new Grepper(Pattern, options, Invert, OnlyMatches);
        } catch(ArgumentException e) {
            Console.Error.WriteLine($"\x1b[1;91mfatal:\x1b[m cannot compile \"{Pattern}\": {e.Message}");
            Environment.Exit(2);
        }

        return returned;
    }

    public Coll.IEnumerable<TaggedStreamReader> GimmeStreams() {
        IO.StreamReader? GimmeReader(string file) {
            try {
                return new(file);
            } catch(Exception e) {
                Console.Error.WriteLine($"\x1b[1;93mwarning:\x1b[m failed to open \"{file}\": {e.Message}");
                return null;
            }
        }

        Coll.IEnumerable<TaggedStreamReader> GimmeStdin() {
            var stdin = Console.OpenStandardInput();
            yield return new TaggedStreamReader(stdin, null, "stdin");
            stdin.Dispose();
        }

        Coll.IEnumerable<TaggedStreamReader> GimmeFile(string filename) {
            if(GimmeReader(filename) is IO.StreamReader reader) {
                yield return new TaggedStreamReader(reader, null, filename);
                reader.Dispose();
            }
        }

        Coll.IEnumerable<TaggedStreamReader> GimmeFiles(string[] files) {
            foreach(string file in files) {
                if(GimmeReader(file) is IO.StreamReader reader) {
                    yield return new TaggedStreamReader(reader, file, file);
                    reader.Dispose();
                }
            }
        }

        return Resources.Length switch {
            0 => GimmeStdin(),
            1 => GimmeFile(Resources[0]),
            _ => GimmeFiles(Resources),
        };
    }
}

class Program {
    static void Main(string[] args) {
        Args parsed = new(args);
        Grepper grepper = parsed.MakeGrepper();

        foreach(var stream in parsed.GimmeStreams()) {
            grepper.Grep(stream);
        }
    }
}
