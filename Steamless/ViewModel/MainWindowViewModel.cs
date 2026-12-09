/**
 * Steamless - Copyright (c) 2015 - 2024 atom0s [atom0s@live.com]
 *
 * This work is licensed under the Creative Commons Attribution-NonCommercial-NoDerivatives 4.0 International License.
 * To view a copy of this license, visit http://creativecommons.org/licenses/by-nc-nd/4.0/ or send a letter to
 * Creative Commons, PO Box 1866, Mountain View, CA 94042, USA.
 *
 * By using Steamless, you agree to the above license and its terms.
 *
 *      Attribution - You must give appropriate credit, provide a link to the license and indicate if changes were
 *                    made. You must do so in any reasonable manner, but not in any way that suggests the licensor
 *                    endorses you or your use.
 *
 *   Non-Commercial - You may not use the material (Steamless) for commercial purposes.
 *
 *   No-Derivatives - If you remix, transform, or build upon the material (Steamless), you may not distribute the
 *                    modified material. You are, however, allowed to submit the modified works back to the original
 *                    Steamless project in attempt to have it added to the original project.
 *
 * You may not apply legal terms or technological measures that legally restrict others
 * from doing anything the license permits.
 *
 * No warranties are given.
 */

namespace Steamless.ViewModel
{
    using API.Events;
    using API.Model;
    using API.Services;
    using GalaSoft.MvvmLight.Command;
    using Microsoft.Win32;
    using Model;
    using Model.Tasks;
    using System;
    using System.Collections.Concurrent;
    using System.Collections.ObjectModel;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Windows;
    using System.Windows.Documents;
    using System.Windows.Input;

    public class MainWindowViewModel : ViewModelBase
    {
        /// <summary>
        /// Internal data service instance.
        /// </summary>
        private readonly IDataService m_DataService;

        /// <summary>
        /// Indicates whether an unpack operation is currently running.
        /// </summary>
        private int m_IsUnpacking;

        /// <summary>
        /// Default Constructor
        /// </summary>
        /// <param name="dataService"></param>
        /// <param name="logService"></param>
        public MainWindowViewModel(IDataService dataService, LoggingService logService)
        {
            // Store the data service instance..
            this.m_DataService = dataService;

            // Initialize the model..
            this.State = ApplicationState.Initializing;
            this.Tasks = new ConcurrentBag<BaseTask>();
            this.Options = new SteamlessOptions();
            this.Log = new ObservableCollection<LogMessageEventArgs>();
            this.ShowAboutView = false;
            this.InputFilePath = string.Empty;

            // Register command callbacks..
            this.OnWindowCloseCommand = new RelayCommand(this.WindowClose);
            this.OnWindowMinimizeCommand = new RelayCommand(WindowMinimize);
            this.OnWindowMouseDownCommand = new RelayCommand<MouseButtonEventArgs>(WindowMouseDown);
            this.OnShowAboutViewCommand = new RelayCommand(() => this.ShowAboutView = !this.ShowAboutView);
            this.OnOpenHyperlinkCommand = new RelayCommand<object>(o =>
            {
                if (o is Hyperlink link && link.NavigateUri != null)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(link.NavigateUri.AbsoluteUri) { UseShellExecute = true });
                    }
                    catch
                    {
                        // Ignore shell launch errors for invalid/unavailable URL handlers..
                    }
                }
            });
            this.OnDragDropCommand = new RelayCommand<DragEventArgs>(this.InputFileDragDrop);
            this.OnPreviewDragEnterCommand = new RelayCommand<DragEventArgs>(this.InputFilePreviewDragEnter);
            this.OnBrowseForInputFileCommand = new RelayCommand(this.BrowseForInputFile);
            this.OnUnpackFileCommand = new RelayCommand(this.UnpackFile);
            this.OnClearLogCommand = new RelayCommand(() => this.ClearLogMessages(this, EventArgs.Empty));

            // Attach logging service events..
            logService.AddLogMessage += this.AddLogMessage;
            logService.ClearLogMessages += this.ClearLogMessages;

            this.AddLogMessage(this, new LogMessageEventArgs("Steamless (c) 2015 - 2024 atom0s [atom0s@live.com]", LogMessageType.Debug));
            this.AddLogMessage(this, new LogMessageEventArgs("Website: http://atom0s.com/", LogMessageType.Debug));

            // Initialize this model..
            this.Initialize();
        }

        /// <summary>
        /// Internal async call to load the main view model.
        /// </summary>
        private async void Initialize()
        {
            // Obtain the Steamless version..
            this.CurrentTask = new StatusTask("초기화 중...");
            this.SteamlessVersion = await this.m_DataService.GetSteamlessVersion();

            // Queue startup tasks in execution order..
            var startupTasks = new BaseTask[]
            {
                new LoadPluginsTask(),
                new StartSteamlessTask()
            };

            foreach (var t in startupTasks)
                this.Tasks.Add(t);

            await this.ProcessStartupTasksAsync(startupTasks);
        }

        /// <summary>
        /// Processes startup tasks sequentially without background polling.
        /// </summary>
        private async Task ProcessStartupTasksAsync(BaseTask[] startupTasks)
        {
            foreach (var task in startupTasks)
            {
                if (this.State == ApplicationState.Closing)
                    return;

                this.CurrentTask = task;
                await this.CurrentTask.StartTask();
            }

            if (this.State == ApplicationState.Initializing)
                this.State = ApplicationState.Running;
        }

        /// <summary>
        /// Adds a message to the message log.
        /// </summary>
        /// <param name="sender">The log message source.</param>
        /// <param name="e">The log message event arguments.</param>
        private void AddLogMessage(object sender, LogMessageEventArgs e)
        {
            if (e == null)
                return;

            // Do not log debug messages if verbose output is disabled..
            if (!this.Options.VerboseOutput && e.MessageType == LogMessageType.Debug)
                return;

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null)
                return;

            // Marshal to UI thread asynchronously to avoid deadlocks..
            if (!dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(new Action(() => this.AddLogMessage(sender, e)));
                return;
            }

            // Format a new LogMessageEventArgs instance instead of mutating shared event args..
            var formattedMessage = e.Message;
            try
            {
                var baseName = sender != null ? sender.GetType().Assembly.GetName().Name : "Unknown";
                formattedMessage = $"[{baseName}] {e.Message}";
            }
            catch
            {
                // Keep original message if assembly name lookup fails..
            }

            this.Log.Add(new LogMessageEventArgs(formattedMessage, e.MessageType));
        }

        /// <summary>
        /// Clears the message log.
        /// </summary>
        /// <param name="sender">The event sender.</param>
        /// <param name="e">The event arguments.</param>
        private void ClearLogMessages(object sender, EventArgs e)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null)
                return;

            // Check if we need to invoke from the dispatcher thread..
            if (!dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(new Action(() => this.ClearLogMessages(sender, e)));
                return;
            }

            this.Log.Clear();
        }

        #region == Window Function Callbacks ==================================================================
        /// <summary>
        /// Command callback for when the window is being closed.
        /// </summary>
        private void WindowClose()
        {
            // Set the launcher state to closing..
            this.State = ApplicationState.Closing;

            // Shutdown the application..
            Application.Current.Shutdown(0);
        }

        /// <summary>
        /// Command callback for when the window is being minimized.
        /// </summary>
        private static void WindowMinimize()
        {
            // Minimize the window..
            if (Application.Current.MainWindow != null)
                Application.Current.MainWindow.WindowState = WindowState.Minimized;
        }

        /// <summary>
        /// Command callback for when the window is being clicked down. (To drag the window.)
        /// </summary>
        /// <param name="args"></param>
        private static void WindowMouseDown(MouseButtonEventArgs args)
        {
            if (args != null && args.ChangedButton == MouseButton.Left && Application.Current?.MainWindow != null)
                Application.Current.MainWindow.DragMove();
        }

        /// <summary>
        /// Handles drag and drop events over the input file textbox.
        /// </summary>
        /// <param name="args"></param>
        private void InputFileDragDrop(DragEventArgs args)
        {
            args.Handled = true;

            // Check for files being dragged..
            if (args.Data.GetDataPresent(DataFormats.FileDrop))
            {
                // Ensure only 1 file is being dropped..
                var files = (string[])args.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length >= 1)
                    this.InputFilePath = files[0];
            }
        }

        /// <summary>
        /// Handles drag and drop events over the input file textbox.
        /// </summary>
        /// <param name="args"></param>
        private void InputFilePreviewDragEnter(DragEventArgs args)
        {
            args.Handled = true;

            // Check for files being dragged..
            if (args.Data.GetDataPresent(DataFormats.FileDrop))
            {
                // Ensure only 1 file is being dropped..
                var files = (string[])args.Data.GetData(DataFormats.FileDrop);
                args.Effects = files != null && files.Length == 1 ? DragDropEffects.Move : DragDropEffects.None;
            }
            else
                args.Effects = DragDropEffects.None;
        }

        /// <summary>
        /// Browses for the input file to be unpacked.
        /// </summary>
        private void BrowseForInputFile()
        {
            // Display the find file dialog..
            var ofd = new OpenFileDialog
            {
                CheckFileExists = true,
                CheckPathExists = true,
                DefaultExt = "*.exe",
                Filter = "실행 파일 (*.exe)|*.exe|모든 파일 (*.*)|*.*",
                FilterIndex = 0,
                InitialDirectory = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory),
                Multiselect = false,
                RestoreDirectory = true
            };

            // Update the input file path..
            var showDialog = ofd.ShowDialog();
            if (showDialog != null && (bool)showDialog)
                this.InputFilePath = ofd.FileName;
        }

        /// <summary>
        /// Unpacks the selected file using the selected plugin.
        /// </summary>
        private async void UnpackFile()
        {
            if (Interlocked.CompareExchange(ref this.m_IsUnpacking, 1, 0) != 0)
                return;

            try
            {
                // Snapshot UI-bound state on the dispatcher thread..
                var pluginIndex = this.SelectedPluginIndex;
                var plugins = this.Plugins;
                var inputFilePath = this.InputFilePath;
                var options = this.Options;

                if (plugins == null || pluginIndex < 0 || pluginIndex >= plugins.Count)
                    return;
                if (string.IsNullOrEmpty(inputFilePath) || !File.Exists(inputFilePath))
                {
                    this.AddLogMessage(this, new LogMessageEventArgs("입력 파일이 존재하지 않습니다.", LogMessageType.Error));
                    return;
                }

                var plugin = plugins[pluginIndex];
                if (plugin == null)
                    throw new InvalidOperationException("Invalid plugin selected.");

                await Task.Run(() =>
                {
                    try
                    {
                        if (plugin.CanProcessFile(inputFilePath))
                            this.AddLogMessage(this, !plugin.ProcessFile(inputFilePath, options)
                                ? new LogMessageEventArgs("파일 언팩에 실패했습니다.", LogMessageType.Error)
                                : new LogMessageEventArgs("파일 언팩에 성공했습니다!", LogMessageType.Success));
                        else
                            this.AddLogMessage(this, new LogMessageEventArgs("파일 언팩에 실패했습니다.", LogMessageType.Error));
                    }
                    catch (Exception ex)
                    {
                        this.AddLogMessage(this, new LogMessageEventArgs("파일 언팩 시도 중 처리되지 않은 예외가 발생했습니다.", LogMessageType.Error));
                        this.AddLogMessage(this, new LogMessageEventArgs("예외:", LogMessageType.Error));
                        this.AddLogMessage(this, new LogMessageEventArgs(ex.Message, LogMessageType.Error));
                    }
                });
            }
            catch (Exception ex)
            {
                this.AddLogMessage(this, new LogMessageEventArgs(ex.Message, LogMessageType.Error));
            }
            finally
            {
                Interlocked.Exchange(ref this.m_IsUnpacking, 0);
            }
        }
        #endregion

        #region == Window Related Properties ==================================================================
        /// <summary>
        /// Gets or sets the window close command.
        /// </summary>
        public RelayCommand OnWindowCloseCommand { get; set; }

        /// <summary>
        /// Gets or sets the window minimize command.
        /// </summary>
        public RelayCommand OnWindowMinimizeCommand { get; set; }

        /// <summary>
        /// Gets or sets the window mouse down command.
        /// </summary>
        public RelayCommand<MouseButtonEventArgs> OnWindowMouseDownCommand { get; set; }

        /// <summary>
        /// Gets or sets the show about view command.
        /// </summary>
        public RelayCommand OnShowAboutViewCommand { get; set; }

        /// <summary>
        /// Gets or sets the open hyperlink command.
        /// </summary>
        public RelayCommand<object> OnOpenHyperlinkCommand { get; set; }

        /// <summary>
        /// Gets or sets the input file textbox drag drop command.
        /// </summary>
        public RelayCommand<DragEventArgs> OnDragDropCommand { get; set; }

        /// <summary>
        /// Gets or sets the input file textbox drag enter command.
        /// </summary>
        public RelayCommand<DragEventArgs> OnPreviewDragEnterCommand { get; set; }

        /// <summary>
        /// Gets or sets the input file browse command.
        /// </summary>
        public RelayCommand OnBrowseForInputFileCommand { get; set; }

        /// <summary>
        /// Gets or sets the unpack file command.
        /// </summary>
        public RelayCommand OnUnpackFileCommand { get; set; }

        /// <summary>
        /// Gets or sets the clear log command.
        /// </summary>
        public RelayCommand OnClearLogCommand { get; set; }
        #endregion

        #region == (All) ViewModel Related Properties =========================================================
        /// <summary>
        /// Gets or sets the applications current state.
        /// </summary>
        public ApplicationState State
        {
            get => this.Get<ApplicationState>("State");
            set => this.Set("State", value);
        }

        /// <summary>
        /// Gets or sets the Steamless version.
        /// </summary>
        public Version SteamlessVersion
        {
            get => this.Get<Version>("SteamlessVersion");
            set => this.Set("SteamlessVersion", value);
        }

        /// <summary>
        /// Gets or sets the current task.
        /// </summary>
        public BaseTask CurrentTask
        {
            get => this.Get<BaseTask>("CurrentTask");
            set => this.Set("CurrentTask", value);
        }

        /// <summary>
        /// Gets or sets the list of tasks.
        /// </summary>
        public ConcurrentBag<BaseTask> Tasks
        {
            get => this.Get<ConcurrentBag<BaseTask>>("Tasks");
            set => this.Set("Tasks", value);
        }

        /// <summary>
        /// Gets or sets if the about view should be seen.
        /// </summary>
        public bool ShowAboutView
        {
            get => this.Get<bool>("ShowAboutView");
            set => this.Set("ShowAboutView", value);
        }
        #endregion

        #region == (Main) ViewModel Related Properties ========================================================
        /// <summary>
        /// Gets or sets the list of plugins.
        /// </summary>
        public ObservableCollection<SteamlessPlugin> Plugins
        {
            get => this.Get<ObservableCollection<SteamlessPlugin>>("Plugins");
            set => this.Set("Plugins", value);
        }

        /// <summary>
        /// Gets or sets the selected plugin index.
        /// </summary>
        public int SelectedPluginIndex
        {
            get => this.Get<int>("SelectedPluginIndex");
            set => this.Set("SelectedPluginIndex", value);
        }

        /// <summary>
        /// Gets or sets the input file path.
        /// </summary>
        public string InputFilePath
        {
            get => this.Get<string>("InputFilePath");
            set => this.Set("InputFilePath", value);
        }

        /// <summary>
        /// Gets or sets the Steamless options.
        /// </summary>
        public SteamlessOptions Options
        {
            get => this.Get<SteamlessOptions>("Options");
            set => this.Set("Options", value);
        }

        /// <summary>
        /// Gets or sets the message log.
        /// </summary>
        public ObservableCollection<LogMessageEventArgs> Log
        {
            get => this.Get<ObservableCollection<LogMessageEventArgs>>("Log");
            set => this.Set("Log", value);
        }
        #endregion
    }
}