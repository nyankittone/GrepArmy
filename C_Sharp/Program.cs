// TODO: Clean up some aspects of the code (using statements)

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

enum SimpleResult {
    Ok,
    Error,
}

class Grepper {
    readonly RE.Regex regex;
    private IPrefixHighlight prefixHighlighter;
    private Txt.StringBuilder lineBuffer;
    private bool InvertMatch;
    private Action<string?, string, RE.MatchCollection> onMatch;
    public bool EverMatched {get; private set;} = false;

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

    private SimpleResult Grep(IO.StreamReader stream, string? resourceName, string? initPrefix) {
        string? prefix = null;

        try {
            string? line = null;
            while((line = stream.ReadLine()) != null) {
                RE.MatchCollection matches = regex.Matches(line);
                if((matches.Count > 0) != InvertMatch) {
                    EverMatched = true;
                    prefix = GetPrefix(prefix, initPrefix);
                    onMatch(prefix, line, matches);
                }
            }
        } catch(Exception e) {
            Console.Error.WriteLine (
                "\x1b[1;93mwarning:\x1b[m failed to read {0}: {1}",
                resourceName == null ? "stream" : resourceName,
                e
            );

            return SimpleResult.Error;
        }

        return SimpleResult.Ok;
    }

    public SimpleResult Grep(TaggedStreamReader reader) {
        return Grep(reader.Reader, reader.Tag, reader.Prefix);
    }
}

// There are soooo many if statements in this class. Makes me feel like this would have to get
// refectored if I kept working on it.
static class FileIters {
    private static IO.StreamReader? GimmeFile(string file) {
        try {
            return new(file);
        } catch(Exception e) {
            Console.Error.WriteLine($"\x1b[1;93mwarning:\x1b[m failed to open \"{file}\": {e.Message}");
            return null;
        }
    }

    private static IO.StreamReader? GimmeStdin() {
        try {
            return new(Console.OpenStandardInput());
        } catch(IO.IOException e) {
            Console.Error.WriteLine($"\x1b[1;93mwarning:\x1b[m cannot open stdin: {e.Message}");
            return null;
        }
    }

    public static Coll.IEnumerable<TaggedStreamReader> GimmeTaggedFile(string filename, bool[] HadIOError) {
        if(filename == "-") {
            foreach(TaggedStreamReader stream in GimmeTaggedStdin(HadIOError)) {
                yield return stream;
            }
        } else if(GimmeFile(filename) is IO.StreamReader stream) {
            yield return new TaggedStreamReader(stream, null, filename);
            stream.Dispose();
        } else {
            HadIOError[0] = true;
        }
    }

    public static Coll.IEnumerable<TaggedStreamReader> GimmeTaggedStdin(bool[] HadIOError) {
        if(GimmeStdin() is IO.StreamReader stream) {
            yield return new TaggedStreamReader(stream, null, "stdin");
            stream.Dispose();
        } else {
            HadIOError[0] = true;
        }
    }

    public static Coll.IEnumerable<TaggedStreamReader> GimmeFiles(string[] files, bool[] HadIOError) {
        foreach(string file in files) {
            if(file == "-") {
                if(GimmeStdin() is IO.StreamReader stream) {
                    yield return new TaggedStreamReader(stream, "stdin", "stdin");
                    stream.Dispose();
                } else {
                    HadIOError[0] = true;
                }
            } else if(GimmeFile(file) is IO.StreamReader stream) {
                yield return new TaggedStreamReader(stream, file, file);
                stream.Dispose();
            } else {
                HadIOError[0] = true;
            }
        }
    }

    private static Coll.IEnumerable<TaggedStreamReader> GimmeDir(string dir, Func<IO.FileSystemInfo, bool> shouldOpen, bool[] HadIOError) {
        // get files and return a stream of them
        // try {
            foreach(string file in IO.Directory.GetFiles(dir)) {
                if(shouldOpen(new IO.FileInfo(file))) {
                    if(file == "-") {
                        if(GimmeStdin() is IO.StreamReader stream) {
                            yield return new TaggedStreamReader(stream, "stdin", "stdin");
                            stream.Dispose();
                        } else {
                            HadIOError[0] = true;
                        }
                    } else if(GimmeFile(file) is IO.StreamReader stream) {
                        yield return new TaggedStreamReader(stream, file, file);
                        stream.Dispose();
                    } else {
                        HadIOError[0] = true;
                    }
                }
            }

            // get directories, check if we can travel into them, and if yes, call this function again
            foreach(string subDir in IO.Directory.GetDirectories(dir)) {
                if(shouldOpen(new IO.DirectoryInfo(subDir))) {
                    foreach(TaggedStreamReader stream in GimmeDir(subDir, shouldOpen, HadIOError)) {
                        yield return stream;
                    }
                }
            }
        // } catch(IO.FileNotFoundException e) {
        //     Console.Error.WriteLine($"\x1b[1;93mwarn:\x1b[m issue reading from {dir}: {e.Message}");
        // }
    }

    public static Coll.IEnumerable<TaggedStreamReader> GimmeFilesRec (
        string[] resources, Func<IO.FileSystemInfo, bool> shouldOpen, bool[] HadIOError
    ) {
        if(resources.Length == 0) {
            foreach(TaggedStreamReader stream in GimmeFilesRec(new string[]{"."}, shouldOpen, HadIOError)) {
                yield return stream;
            }
        }

        if(resources.Length == 1 && IO.File.Exists(resources[0])) {
            foreach(TaggedStreamReader stream in GimmeTaggedFile(resources[0], HadIOError)) {
                yield return stream;
            }
        } else foreach(string path in resources) {
            if(IO.Directory.Exists(path)) {
                foreach(TaggedStreamReader stream in GimmeDir(path, shouldOpen, HadIOError)) {
                    yield return stream;
                }
            } else if(path == "-") {
                if(GimmeStdin() is IO.StreamReader stream) {
                    yield return new TaggedStreamReader(stream, "stdin", "stdin");
                    stream.Dispose();
                } else {
                    HadIOError[0] = true;
                }
            }else if(GimmeFile(path) is IO.StreamReader stream) {
                yield return new TaggedStreamReader(stream, path, path);
                stream.Dispose();
            } else {
                HadIOError[0] = true;
            }
        }
    }
}

// I'm about to write a fuck ton of boilerplate just to represent some simple concept, aren't I? 
// When implementing traits on a type in Rust, I can handle this, but idk, something like this
// feels like it's a lot for what I'm trying to do... perhaps after doing this, I should learn some
// of the fundamental interfaces in C#, just like I know the fundamental traits in Rust.
// Shoutout to inheritance, fr fr. Evil yet alluring, just like me >:3c
abstract class Streamer {
    protected bool[] BoxedError = new bool[] {false};
    public abstract Coll.IEnumerable<TaggedStreamReader> GimmeStreams();

    // Having an explicit getter function isn't exactly idiomatic C#, but 
    // I didn't break encapsulation, and it works. So I don't really care 
    // that much.                                                         
    public bool HadIOError() => BoxedError[0];
}

class StdinStreamer : Streamer {
    public override Coll.IEnumerable<TaggedStreamReader> GimmeStreams() {
        IO.StreamReader? stdin = null;
        try {
            stdin = new(Console.OpenStandardInput());
        } catch(IO.IOException e) {
            Console.Error.WriteLine($"\x1b[1;93mwarning:\x1b[m cannot open stdin: {e.Message}");
            this.BoxedError[0] = true;
        }

        yield return new TaggedStreamReader(stdin!, null, "stdin");
        stdin!.Dispose();
    }
}

class FileStreamer : Streamer {
    private string filename;
    public FileStreamer(string filename) {
        this.filename = filename;
    }

    public override Coll.IEnumerable<TaggedStreamReader> GimmeStreams() {
        return FileIters.GimmeTaggedFile(filename, this.BoxedError);
    }
}

class FilesStreamer : Streamer {
    private string[] files;
    public FilesStreamer(string[] files) {
        this.files = files;
    }

    public override Coll.IEnumerable<TaggedStreamReader> GimmeStreams() {
        return FileIters.GimmeFiles(files, this.BoxedError);
    }
}

class RecFilesStreamer : Streamer {
    private string[] resources;
    private Func<IO.FileSystemInfo, bool> shouldOpen;

    public RecFilesStreamer(string[] resources, Func<IO.FileSystemInfo, bool> shouldOpen) {
        this.resources = resources;
        this.shouldOpen = shouldOpen;
    }

    public override Coll.IEnumerable<TaggedStreamReader> GimmeStreams() {
        return FileIters.GimmeFilesRec(resources, shouldOpen, this.BoxedError);
    }
}

enum RecurseOption {
    DoNotRecurse,
    RecurseNoSymlink,
    RecurseAlways,
}

struct Args {
    public bool Help {get; } = false;
    public bool CaseSensitive {get; } = true;
    public bool Invert {get; } = false;
    public bool OnlyMatches {get; } = false;
    public RecurseOption Recursive {get; } = RecurseOption.DoNotRecurse;

    public string? Pattern {get; } = null;
    public string[]? Resources {get; } = null;

    private static void ParsingError(string message) {
        Console.Error.WriteLine(
            $"\x1b[1;91mfatal:\x1b[m {message}!\nRun `grep --help` for help."
        );
        Environment.Exit(3);
    }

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
                        case 'r':
                            Recursive = RecurseOption.RecurseNoSymlink;
                            break;
                        case 'R':
                            Recursive = RecurseOption.RecurseAlways;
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
        } catch(ArgumentOutOfRangeException) {
            if(!Help) {
                ParsingError("no arguments provided");
            }

            Pattern = null;
            Resources = null;
        }
    }

    private void PrintHelp() {
        (
            string Reset,
            string Main,
            string Opt,
            string Flag,
            string Req,
            string Pos,
            string StopFlag
        ) hl = Console.IsOutputRedirected ? ("", "", "", "", "", "", "") : (
            "\x1b[m",
            "\x1b[0;1m",
            "\x1b[0;1m",
            "\x1b[1;96m",
            "\x1b[1;91m",
            "\x1b[1;93m",
            "\x1b[1;90m"
        );

        Console.WriteLine(
            $"{hl.Main}usage:{hl.Reset} grep {hl.Opt}[{hl.Flag}-iorRv{hl.Opt}]{hl.Reset} " + 
            $"{hl.Opt}[{hl.Flag}--help{hl.Opt}]{hl.Reset} " + 
            $"{hl.Opt}[{hl.StopFlag}--{hl.Opt}]{hl.Reset} " + 
            $"{hl.Req}<{hl.Pos}pattern{hl.Req}>{hl.Reset} " +
            $"{hl.Opt}[{hl.Pos}(file or directory){hl.Reset}...{hl.Opt}]{hl.Reset}\n\n" +
            $"This is a clone of the grep utility that is part of POSIX-like operating systems.\n" +
            $"It scans though files and/or directories of files and matches individual lines in\n" +
            $"each file against a regex pattern. On a match, the line in question is printed to\n" +
            $"the standard output.\n" +
            $"This version of grep implements a subset of the options expected in both the POSIX\n" +
            $"spec and in GNU grep. This was written to test if I can write a decent grep clone\n" +
            $"in C#, using the built-in regex parsing in .NET.\n\n" +
            $"{hl.Main}Positionals:{hl.Reset}\n" +
            $"  {hl.Pos}pattern{hl.Reset}              regex pattern to match lines against.\n" +
            $"  {hl.Pos}(file or directory){hl.Reset}  A path to either a file or directory on the file system.\n" +
            $"                       Directories will only be opened if either -r or -R are\n" +
            $"                       specified. If the parameter is \"-\", standard input is\n" +
            $"                       opened instead of a file; use \"./-\" to refer to a file\n" +
            $"                       named \"-\".\n\n" +
            $"{hl.Main}Options:{hl.Reset}\n" +
            $"  {hl.Flag}-i{hl.Reset}      Perform case-insensitive matching.\n" +
            $"  {hl.Flag}-o{hl.Reset}      For each line match, print each substring that matchesd the pattern\n" +
            $"          line-by-line.\n" +
            $"  {hl.Flag}-r{hl.Reset}      Recursively search directories passed for pattern matches in their\n" +
            $"          files, but don't open files or directories that are symlinks unless they\n" +
            $"          are specified on the command line.\n" +
            $"  {hl.Flag}-R{hl.Reset}      Like -r, except it doesn't care about symlinks.\n" +
            $"  {hl.Flag}-v{hl.Reset}      Invert matches; print the lines that don't match against the pattern,\n" +
            $"          and hide lines that do match.\n" +
            $"  {hl.Flag}--help{hl.Reset}  Print this help text and exit."
        );
    }

    public void ExitIfHelp() {
        if(Help) {
            PrintHelp();
            Environment.Exit(0);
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

    public Streamer MakeStreamer() {
        // TODO: There's 100% a better way to pattern-match this. I just forgot it lmao
        return (Recursive, Resources.Length) switch {
            (RecurseOption.RecurseAlways, _) => new RecFilesStreamer(Resources, (_) => true),
            (RecurseOption.RecurseNoSymlink, _) => new RecFilesStreamer(Resources, (info) => {
                return info.ResolveLinkTarget(false) is null;
            }),
            (RecurseOption.DoNotRecurse, 0) => new StdinStreamer(),
            (RecurseOption.DoNotRecurse, 1) => new FileStreamer(Resources[0]),
            (RecurseOption.DoNotRecurse, _) => new FilesStreamer(Resources),
        };
    }
}

class Program {
    static void Main(string[] args) {
        Args parsed = new(args);
        parsed.ExitIfHelp();

        Grepper grepper = parsed.MakeGrepper();
        Streamer streamer = parsed.MakeStreamer();

        foreach(var stream in streamer.GimmeStreams()) {
            grepper.Grep(stream);
        }

        Environment.Exit((streamer.HadIOError(), grepper.EverMatched) switch {
            (false, false) => 1,
            (false, true) => 0,
            (true, _) => 2,
        });
    }
}
