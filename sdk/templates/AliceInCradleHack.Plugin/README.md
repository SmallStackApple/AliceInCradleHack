# MyPlugin

Build the extension:

```powershell
dotnet restore
dotnet build -c Release
```

Create a ZIP suitable for extraction under the client's `Extensions` directory:

```powershell
dotnet build -c Release -t:PackagePlugin
```

The unpacked directory is `bin/Release/net481/plugin/MyPlugin/`. Run `hello` or `hello Alice` in the client console after loading it.

To generate a complete client directory with this extension already installed, run `dotnet build -c Release -t:PackageReadyToInject`. Set `AliceInCradleHackClientDir` or `ALICE_IN_CRADLE_CLIENT` if the client is not in a sibling `AliceInCradleHack/build` directory.

The extension uses the current host API. Keep `Dispose` synchronized with every registration made in `Initialize`.
