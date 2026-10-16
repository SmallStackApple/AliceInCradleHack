using AliceInCradleHack.Injector.ViewModels;

namespace AliceInCradleHack.Injector.Models
{
    /// <summary>
    /// A running AliceInCradle.exe process candidate for injection.
    /// </summary>
    public class GameProcess : ViewModelBase
    {
        private bool _isInjected;

        public int Id { get; set; }
        public string WindowTitle { get; set; }
        public string Path { get; set; }
        public bool Is64Bit { get; set; }

        /// <summary>Whether the payload's injected-marker mutex exists for this process.</summary>
        public bool IsInjected
        {
            get => _isInjected;
            set => Set(ref _isInjected, value);
        }

        public string Architecture => Is64Bit ? "x64" : "x86";
        public string DisplayTitle =>
            string.IsNullOrWhiteSpace(WindowTitle) ? "AliceInCradle.exe" : WindowTitle;
    }
}
