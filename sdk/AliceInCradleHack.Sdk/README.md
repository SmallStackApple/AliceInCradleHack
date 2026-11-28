# AliceInCradleHack SDK

`AliceInCradleHack.Sdk` provides compile-only references and deployment packaging for classic AliceInCradleHack extensions. It does not change the extension runtime or require a new entry-point API.

## Plugin project

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net481</TargetFramework>
    <PlatformTarget>x64</PlatformTarget>
    <LangVersion>12.0</LangVersion>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="AliceInCradleHack.Sdk" Version="0.1.1" PrivateAssets="all" />
  </ItemGroup>
</Project>
```

Build normally:

```powershell
dotnet build -c Release
```

The deployment directory is written to `bin\Release\net481\plugin\<AssemblyName>\`. It contains the plugin DLL, optional PDB, files declared as `PluginContent`, and only the plugin's own managed dependencies under `lib\`.

Create a ZIP whose top-level directory can be extracted directly under the client's `Extensions` directory:

```powershell
dotnet build -c Release -t:PackagePlugin
```

## Ready-to-inject client directory

Generate a clean client directory with the plugin already installed under `Extensions`:

```powershell
dotnet build -c Release -t:PackageReadyToInject
```

The output is `bin\Release\net481\ready-to-inject\`. Start the game and run its `AliceInCradleHackInjector.exe`; this target itself never starts the game or injects.

The client directory is resolved in this order:

1. `-p:AliceInCradleHackClientDir=<client-build-directory>`;
2. the `ALICE_IN_CRADLE_CLIENT` environment variable;
3. `..\AliceInCradleHack\build` relative to the plugin project.

Only client runtime files, `lib`, and the current plugin are copied. Local configuration, logs, other plugins, game references, and `Kaleidoscopic.dll` are not collected.

## Package content files

```xml
<ItemGroup>
  <PluginContent Include="config.json" />
  <PluginContent Include="assets\**\*" />
</ItemGroup>
```

## Optional game references

Basic extensions that only use client APIs do not need game or Unity DLLs. Advanced extensions can reference selected assemblies from their own local game installation:

```xml
<PropertyGroup>
  <AliceInCradleHackGameManagedDir>C:\Games\AliceInCradle\AliceInCradle_Data\Managed</AliceInCradleHackGameManagedDir>
</PropertyGroup>
<ItemGroup>
  <GameReference Include="Assembly-CSharp" />
  <GameReference Include="UnityEngine.CoreModule" />
</ItemGroup>
```

Do not copy or redistribute these game assemblies. `AliceInCradleHack`, `0Harmony`, and game references are always compile-only. Ordinary third-party `PackageReference` dependencies are copied to the package's private `lib` directory.

## Runtime compatibility

This SDK preserves the existing `AliceInCradleHack.extension.Extension` contract. Extensions still run in the host AppDomain, must undo their registrations in `Dispose`, and cannot be unloaded from memory independently. Private `lib` directories provide packaging separation, not full assembly-version isolation.
