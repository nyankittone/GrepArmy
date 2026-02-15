// TODO: Implement a grep clone in C#, with minimal prior knowledge to this language.
// It should look for matching regex patterns in at least one file (maybe more! :3), use any flavor
// of regex I want, and have support for some basic flags (exact string match, -i, --help, -v, -o,
// -R)

using System;
using IO = System.IO;
using RE = System.Text.RegularExpressions;
namespace GrepThing;

class Greppy {
    public static void GrepLine(string line, RE.Regex pattern) {
        if(pattern.IsMatch(line)) {
            Console.WriteLine(line);
        }
    }
}

class Program {
    static void Main(string[] args) {
        // parse command line arguments to get a list of files
        // if the list is empty, read from the stdin stream
        // else, take all the files and get the stream for them
        // If the list of streams exceed 1, configuure the matcher to print an associated filename

        if(args.Length == 0) {
            Console.Error.WriteLine("\x1b[1;91mfatal:\x1b[m no argument for regex provided!");
            Environment.Exit(69);
        }

        Console.Error.WriteLine("Made it here");

        RE.Regex? pattern = null;
        try {
            pattern = new RE.Regex(args[0]);
        } catch(ArgumentException e) { // TODO: Experiment with custom exception handling here.
            Console.Error.WriteLine($"\x1b[1;91mfatal: \x1b[m cannot compile \"{args[0]}\": {e.Message}");
            Environment.Exit(67);
        }

        Console.WriteLine($"Using regex pattern {pattern}");

        IO.StreamReader reader = new(Console.OpenStandardInput());

        // TODO: Figure out how foreach actually works, and the kind of interface it expects, and
        // how I can take a StreamReader and get an iterator over lines and feed that into a
        // foreach.
        string? line = null;
        while((line = reader.ReadLine()) != null) {
            Greppy.GrepLine(line, pattern);
        }
    }
}
