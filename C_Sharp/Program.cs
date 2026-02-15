// TODO: Implement a grep clone in C#, with minimal prior knowledge to this language.
// It should look for matching regex patterns in at least one file (maybe more! :3), use any flavor
// of regex I want, and have support for some basic flags (exact string match, -i, --help, -v, -o,
// -R)

// TODO: Implement exact string highlighting
// TODO: Implement not doing highlighting if stdout is not a terminal
// TODO: Implement -i, --help, -v, -o, -R

using System;
using IO = System.IO;
using RE = System.Text.RegularExpressions;
using Coll = System.Collections.Generic;
namespace GrepThing;

class Grepper {
    readonly RE.Regex regex;

    public Grepper(string pattern) {
        regex = new RE.Regex(pattern);
    }

    // For simplicity's sake, I will just have this take responsibility of printing to stdout. The
    // hard part anyway is coming up with a unified way to represent configuration of this how this
    // should grep.
    // TODO: Don't use bool here, use an enum with a more descriptive name
    private bool Grep(IO.StreamReader stream, string? resourceName, string? prefix) {
        // TODO: Figure out how foreach actually works, and the kind of interface it expects, and
        // how I can take a StreamReader and get an iterator over lines and feed that into a
        // foreach.
        try {
            string? line = null;
            while((line = stream.ReadLine()) != null) {
                if(regex.IsMatch(line)) {
                    Console.WriteLine("{0}{1}", prefix == null ? "" : $"{prefix}:", line);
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

        // TODO: use a more functional solution here :3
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

        if(args.Length == 0) {
            Console.Error.WriteLine("\x1b[1;91mfatal:\x1b[m no argument for regex provided!");
            Environment.Exit(69);
        }

        Grepper? grepper = null;
        try {
            grepper = new Grepper(args[0]);
        } catch(ArgumentException e) { // TODO: Experiment with custom exception handling here.
            Console.Error.WriteLine($"\x1b[1;91mfatal: \x1b[m cannot compile \"{args[0]}\": {e.Message}");
            Environment.Exit(67);
        }

        GrepFromFilenames(grepper, args[1..]);
    }
}
