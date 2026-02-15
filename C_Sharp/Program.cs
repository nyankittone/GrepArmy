// TODO: Implement a grep clone in C#, with minimal prior knowledge to this language.
// It should look for matching regex patterns in at least one file (maybe more! :3), use any flavor
// of regex I want, and have support for some basic flags (exact string match, -i, --help, -v, -o,
// -R)

using System;
namespace GrepThing;

class Program {
    private static string Normalize(string input) {
        return String.Join (
            " ",
            input.Split(" ", StringSplitOptions.RemoveEmptyEntries)
                .Select(s => Char.ToUpper(s[0]) + s[1..].ToLower())
        );
    }

    static void Main(string[] args) {
        Console.Write($"There are {args.Length} arguments passed.");
        if(args.Length > 0) {
            Console.WriteLine(" They are:");
            foreach(string arg in args) {
                Console.WriteLine($"\"{arg}\""); // We have modern string interpolation!
            }
        } else {
            Console.WriteLine();
        }

        Console.Error.Write("\x1b[1;95mWho are you, by the way? \x1b[97m>\x1b[m ");
        string? name = Console.ReadLine();

        // There's gotta be a better way of doing the following.
        if(name == null) {
            Console.Error.WriteLine("Uhmmm, I still don't know what your name is... screw you.");
            return;
        }

        // String formatting in this way also works. But it's worse since if an interpolation error
        // occurs, you won't know until runtime.
        Console.Error.WriteLine("Nice to meet you, \x1b[1;97m{0}\x1b[m!", Normalize(name));
    }
}
