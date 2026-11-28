using System;
using AliceInCradleHack.command;
using AliceInCradleHack.utils.client;

namespace MyPlugin
{
    public sealed class HelloCommand : Command
    {
        public override string Name => "hello";

        public override string Description => "Prints a greeting from MyPlugin.";

        public override string Usage => "hello [name]";

        public override void Execute(string[] args)
        {
            string who = args.Length > 0 ? string.Join(" ", args) : "world";
            Console.WriteLine($"Hello, {who}!");
            Log.Info($"Hello command executed for {who}");
        }
    }
}
