using System.Windows;
using AliceInCradleHack.Injector.Views;

namespace AliceInCradleHack.Injector
{
    public partial class App : Application
    {
        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // The splash lives outside the normal shutdown lifecycle.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var splash = new SplashWindow();
            await splash.RunAsync();

            var main = new MainWindow();
            MainWindow = main;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            main.ShowWithAnimation();

            await splash.CloseWithFadeAsync();
        }
    }
}
