using AliceInCradleHack.command;
using AliceInCradleHack.extension;
using AliceInCradleHack.utils.client;

namespace MyPlugin
{
    public sealed class MyPlugin : Extension
    {
        private readonly HelloCommand _hello = new HelloCommand();

        public override string Name => "MyPlugin";

        public override string Description => "A minimal AliceInCradleHack extension.";

        public override void Initialize()
        {
            Log.Info($"[{Name}] Loading from {CurrentFolder}");
            CommandManager.Instance.RegisterCommand(_hello);
        }

        public override void Dispose()
        {
            CommandManager.Instance.UnregisterCommand(_hello.Name);
            Log.Info($"[{Name}] Unloaded");
        }
    }
}
