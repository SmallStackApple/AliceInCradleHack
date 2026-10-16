using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AliceInCradleHack.Injector.Core;
using AliceInCradleHack.Injector.Models;

namespace AliceInCradleHack.Injector.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private const string ProcessName = "AliceInCradle";
        private const string PayloadFileName = "AliceInCradleHack.dll";
        private const string PayloadNamespace = "AliceInCradleHack";
        private const string PayloadClass = "InjectEntry";
        private const string PayloadMethod = "Inject";
        private const string InjectedMutexPrefix = "AliceInCradleHack.Injected.";

        private GameProcess _selectedProcess;
        private string _status = "Ready";
        private string _statusKind = "Info";
        private bool _isBusy;
        private bool _isEmpty = true;
        private bool _autoInjectAttempted;

        public MainViewModel()
        {
            RefreshCommand = new RelayCommand(_ => Refresh(), _ => !IsBusy);
            InjectCommand = new RelayCommand(async _ => await InjectAsync(),
                _ => SelectedProcess != null && !SelectedProcess.IsInjected && !IsBusy);

            Refresh();
        }

        public ObservableCollection<GameProcess> Processes { get; } = new ObservableCollection<GameProcess>();

        public RelayCommand RefreshCommand { get; }

        public RelayCommand InjectCommand { get; }

        public GameProcess SelectedProcess
        {
            get => _selectedProcess;
            set
            {
                if (Set(ref _selectedProcess, value))
                    InjectCommand.RaiseCanExecuteChanged();
            }
        }

        public string Status
        {
            get => _status;
            private set => Set(ref _status, value);
        }

        /// <summary>Info | Success | Error — drives the status color animation.</summary>
        public string StatusKind
        {
            get => _statusKind;
            private set => Set(ref _statusKind, value);
        }

        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (Set(ref _isBusy, value))
                {
                    RefreshCommand.RaiseCanExecuteChanged();
                    InjectCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool IsEmpty
        {
            get => _isEmpty;
            private set => Set(ref _isEmpty, value);
        }

        private void SetStatus(string message, string kind)
        {
            Status = message;
            StatusKind = kind;
        }

        public async void Refresh()
        {
            IsBusy = true;
            SetStatus("Refreshing process list...", "Info");

            List<GameProcess> found = await Task.Run(FindGameProcesses);

            Processes.Clear();
            foreach (GameProcess p in found)
                Processes.Add(p);

            IsEmpty = Processes.Count == 0;
            SelectedProcess = Processes.Count > 0 ? Processes[0] : null;

            SetStatus(IsEmpty ? "No AliceInCradle.exe process found" : $"Found {Processes.Count} AliceInCradle.exe process(es)",
                      IsEmpty ? "Info" : "Success");
            IsBusy = false;

            TryAutoInject();
        }

        /// <summary>
        /// Exactly one candidate and not injected yet → inject automatically, once per launch.
        /// </summary>
        private async void TryAutoInject()
        {
            if (_autoInjectAttempted || Processes.Count != 1 || Processes[0].IsInjected)
                return;

            _autoInjectAttempted = true;
            await Task.Delay(400);

            if (InjectCommand.CanExecute(null))
                await InjectAsync();
        }

        private static List<GameProcess> FindGameProcesses()
        {
            var result = new List<GameProcess>();

            foreach (Process p in Process.GetProcessesByName(ProcessName))
            {
                try
                {
                    string path = string.Empty;
                    try { path = p.MainModule?.FileName ?? string.Empty; } catch { /* access denied etc. */ }

                    bool is64Bit = false;
                    IntPtr handle = Native.OpenProcess(ProcessAccessRights.PROCESS_QUERY_LIMITED_INFORMATION, false, p.Id);
                    if (handle != IntPtr.Zero)
                    {
                        try { is64Bit = ProcessUtils.Is64BitProcess(handle); }
                        finally { Native.CloseHandle(handle); }
                    }

                    result.Add(new GameProcess
                    {
                        Id = p.Id,
                        WindowTitle = p.MainWindowTitle,
                        Path = path,
                        Is64Bit = is64Bit,
                        IsInjected = IsAlreadyInjected(p.Id)
                    });
                }
                catch { /* process exited between enumeration and inspection */ }
            }

            return result;
        }

        /// <summary>
        /// The payload creates a named mutex on injection; its presence means this
        /// process is already injected.
        /// </summary>
        private static bool IsAlreadyInjected(int pid)
        {
            if (!Mutex.TryOpenExisting(InjectedMutexPrefix + pid, out Mutex mutex))
                return false;
            mutex.Dispose();
            return true;
        }

        private async Task InjectAsync()
        {
            GameProcess target = SelectedProcess;
            if (target == null || target.IsInjected) return;

            IsBusy = true;
            SetStatus($"Injecting into PID {target.Id}...", "Info");

            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;

                // Load the payload assembly.
                string dllPath = Path.Combine(baseDir, PayloadFileName);
                if (!File.Exists(dllPath))
                {
                    SetStatus($"{PayloadFileName} not found — place it next to the injector", "Error");
                    return;
                }

                byte[] payload = File.ReadAllBytes(dllPath);

                await Task.Run(() =>
                {
                    // Rewrite MainFolder.GetMainFolder() to return this directory,
                    // then inject and invoke AliceInCradleHack.InjectEntry:Inject().
                    byte[] patched = PayloadPatcher.PatchMainFolder(payload, baseDir);

                    using (var injector = new Core.Injector(target.Id))
                    {
                        injector.Inject(patched, PayloadNamespace, PayloadClass, PayloadMethod);
                    }
                });

                target.IsInjected = true;
                InjectCommand.RaiseCanExecuteChanged();
                SetStatus($"Injected successfully (PID {target.Id})", "Success");
            }
            catch (Exception ex)
            {
                SetStatus("Injection failed: " + ex.Message, "Error");
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
