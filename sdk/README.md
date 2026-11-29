# 插件开发套件 / Extension SDK

本目录提供不改变现有运行时 API 的插件开发工具链：

- `AliceInCradleHack.Sdk`：仅编译引用、游戏程序集按需引用、部署目录及 ZIP 打包规则。
- `templates/AliceInCradleHack.Plugin`：可通过 `dotnet new` 安装的 C# 插件模板。

## 构建 SDK 包

在仓库根目录执行：

```powershell
dotnet pack sdk/AliceInCradleHack.Sdk/AliceInCradleHack.Sdk.csproj -c Release
```

默认先构建 `Release|x64` 完整客户端（宿主和注入器），再将宿主 DLL 放入 SDK 的仅编译引用目录。这样生成的 `build` 目录也可直接用于 `PackageReadyToInject`。包输出到：

```text
artifacts/sdk/AliceInCradleHack.Sdk.0.1.1.nupkg
```

如果宿主已经由 CI 构建，可增加：

```powershell
-p:AliceInCradleHackSkipHostBuild=true
```

## 安装项目模板

```powershell
dotnet new install ./sdk/templates/AliceInCradleHack.Plugin
```

创建项目：

```powershell
dotnet new aic-plugin -n MyPlugin
cd MyPlugin
```

模板使用 `AliceInCradleHack.Sdk` `0.1.1`。可通过 `--SdkVersion` 指定其他版本：

```powershell
dotnet new aic-plugin -n MyPlugin --SdkVersion 0.1.1
```

使用本地 SDK 包还原：

```powershell
dotnet restore --source https://api.nuget.org/v3/index.json --source ../AliceInCradleHack/artifacts/sdk
dotnet build -c Release --no-restore
```

若 SDK 已发布到配置的 NuGet 源，正常执行 `dotnet restore` 和 `dotnet build` 即可。

## 构建和部署插件

```powershell
dotnet build -c Release
dotnet build -c Release -t:PackagePlugin
```

普通构建生成 `bin/Release/net481/plugin/MyPlugin/`；`PackagePlugin` 额外生成 ZIP。将插件目录解压到 `<主目录>/Extensions/` 后启动客户端即可。

生成已经安装插件的完整客户端目录：

```powershell
dotnet build -c Release -t:PackageReadyToInject
```

输出 `bin/Release/net481/ready-to-inject/`。启动游戏后运行其中的 `AliceInCradleHackInjector.exe` 即可；该目标不会自动启动游戏或注入。客户端目录依次通过 `AliceInCradleHackClientDir` 属性、`ALICE_IN_CRADLE_CLIENT` 环境变量和相邻的 `../AliceInCradleHack/build` 发现。只收集客户端运行文件、`lib` 和当前插件，不复制本机配置、其他插件或游戏编译引用。

基础插件不需要复制宿主、Harmony、Unity 或游戏 DLL。插件自己的第三方托管依赖会进入其私有 `lib/` 目录。需要直接访问游戏类型时，通过 `AliceInCradleHackGameManagedDir` 和 `GameReference` 引用本机游戏文件，详见 [SDK 包说明](AliceInCradleHack.Sdk/README.md)。

## 兼容性边界

该 SDK 保留现有 `Extension`、`Command`、`Module` 等 API。插件仍需在 `Dispose` 中注销资源，且程序集不能从默认 AppDomain 独立卸载。后续稳定 API 与自动资源托管可在不推翻此工具链的基础上增加。
