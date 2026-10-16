using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Animation;

namespace AliceInCradleHack.Injector.Views
{
    public partial class SplashWindow : Window
    {
        public SplashWindow()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Shows the splash: fades in, gently scales the title up, holds, then returns.
        /// </summary>
        public async Task RunAsync()
        {
            Show();

            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var scaleUp = new DoubleAnimation(0.92, 1.0, TimeSpan.FromMilliseconds(420))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            BeginAnimation(OpacityProperty, fadeIn);
            var scale = TitleText.RenderTransform as System.Windows.Media.ScaleTransform;
            scale?.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, scaleUp);
            scale?.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, scaleUp);

            await Task.Delay(800);
        }

        /// <summary>
        /// Fades the splash out and closes it.
        /// </summary>
        public async Task CloseWithFadeAsync()
        {
            var tcs = new TaskCompletionSource<bool>();
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += (s, e) => tcs.TrySetResult(true);
            BeginAnimation(OpacityProperty, fadeOut);
            await tcs.Task;
            Close();
        }
    }
}
