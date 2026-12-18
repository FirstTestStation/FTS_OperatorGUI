using FTS_OperatorGUI.Helpers;
using FTS_OperatorGUI.Models;
using FTS_OperatorGUI.Services;  // for OpenTapLocator
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using MaterialDesignThemes.Wpf;
using Microsoft.VisualBasic.Logging;
using Microsoft.Win32;
using OpenTap;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;


namespace FTS_OperatorGUI
{
    public partial class MainWindow : Window
    {
        public static MainWindow? Instance { get; private set; }

        public ObservableCollection<string> RecentTestPlans { get; set; } = new();
        public ObservableCollection<string> RecentTestSettings { get; set; } = new();
        // Store the original hierarchical step collection
        private ObservableCollection<StepInfo> OriginalRootSteps = new();

        private readonly List<(LogLevel Level, string Message)> _allLogEntries = new();
        private readonly TestPlanModel testPlanModel;
        private GuiResultListener? _guiListener;
        private GuiLogListener? _guiLogListener;
        private TapResultListener? _tapListener;
        private StepResultListener? _stepResultListener;
        private readonly LineColorizer StatusColorizer;
        private readonly ConsoleResultListener _consoleReporter = new();

        // Log batching: producers (any thread) only enqueue, a UI timer appends in batches
        private readonly System.Collections.Concurrent.ConcurrentQueue<(LogLevel Level, string Text)> _pendingLogs = new();
        private DispatcherTimer? _logFlushTimer;
        private const int MaxLogEntries = 5000;
        public string? CurrentSerialNumber => testPlanModel?.SerialNumber;
        public GuiLogListener? GuiLogListener => _guiLogListener;

        public MainWindow()
        {
            Instance = this;

            testPlanModel = new TestPlanModel
            {
                PlanVerdict = OpenTap.Verdict.Inconclusive
            };

            this.DataContext = testPlanModel;

            InitializeComponent();

            // Show the app version in the window title and the OpenTAP runtime version in the menu bar
            var appVersion = typeof(MainWindow).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion?.Split('+')[0] ?? "dev";

            var openTapAsm = typeof(OpenTap.TestPlan).Assembly;
            var openTapVersion = FileVersionInfo.GetVersionInfo(openTapAsm.Location)
                .ProductVersion?.Split('+')[0];

            Title = $"Operator GUI v{appVersion}";
            OpenTapVersionText.Text = $"OpenTAP {openTapVersion}";




            StatusColorizer = new LineColorizer();
            StatusBox.TextArea.TextView.LineTransformers.Add(StatusColorizer);

            // Flush queued log messages to the StatusBox in batches (100 ms)
            _logFlushTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(100)
            };
            _logFlushTimer.Tick += (s, e) => FlushPendingLogs();
            _logFlushTimer.Start();

            SetupLogging(); // moved on app startup

#if DEBUG
    // EngineSettings.Current is only touched in DEBUG: it forces the OpenTAP settings load
    Debug.WriteLine($"SessionLogPath MainWindow = {EngineSettings.Current.SessionLogPath}");
    Debug.WriteLine($"GUI current dir: {Environment.CurrentDirectory}");
#endif

            SetLogo("logo.png");

            LoadRecentTestPlans();
            LoadRecentTestSettings();

            // Create a filtered view of PlanSteps to show only visible items
            var collectionView = CollectionViewSource.GetDefaultView(testPlanModel.PlanSteps);
            collectionView.Filter = (item) =>
            {
                if (item is StepInfo step)
                    return step.IsVisible;
                return true;
            };

            OpenTap.UserInput.SetInterface(new FTS_OperatorGUI.Services.WpfUserInput());
#if DEBUG
    Debug.WriteLine("UserInput.Interface = " + OpenTap.UserInput.GetInterface()?.GetType().Name);
#endif

            InitializeMessageBusHandler();

            // Listen for key presses
            this.PreviewKeyDown += MainWindow_PreviewKeyDown;

            // Subscribe to FlatSteps changes so we can scroll when Passed changes
            testPlanModel.FlatSteps.CollectionChanged += FlatSteps_CollectionChanged;

            // Start on app launch
            ResultListenerHelper.StartNetworkRetryLoop();

            Closed += (s, e) => ResultListenerHelper.StopNetworkRetryLoop();
        }


        private void FlatSteps_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null)
            {
                foreach (StepInfo step in e.NewItems)
                {
                    step.PropertyChanged += Step_PropertyChanged;
                }
            }
        }

        private void Step_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(StepInfo.TestState) &&
                sender is StepInfo step)
            {
                MainPanel.UpdateLayout();
                MainPanel.ScrollIntoView(step);
            }
        }



        public static void SetLogo(string fileName)
        {
            if (Application.Current.MainWindow is not MainWindow mw || mw.GuiLogListener == null)
                return;

            var log = mw.GuiLogListener; // your GuiLogListener instance

            string? realExePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(realExePath)) return;

            string launchDir = Path.GetDirectoryName(realExePath)!;

            List<string> searchPaths = new List<string>
    {
        Path.Combine(launchDir, "Logo", fileName),
        Path.Combine(launchDir, "Packages", "Fts_operatorGUI", "Logo", fileName)
    };

            string? parentDir = Directory.GetParent(launchDir)?.FullName;
            if (parentDir != null)
                searchPaths.Add(Path.Combine(parentDir, "Packages", "Fts_operatorGUI", "Logo", fileName));

            // Check paths
            foreach (var path in searchPaths)
            {
                string status = File.Exists(path) ? "[FOUND]" : "[MISSING]";
                //   log.ReportLog($"{status} {path}", "Debug");
            }

            string? logoToLoad = searchPaths.FirstOrDefault(File.Exists);

            if (logoToLoad != null)
            {
                try
                {
                    BitmapImage bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(logoToLoad, UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    mw.LogoImage.Source = bitmap;

                    log.ReportLog($"SUCCESS: Loaded {logoToLoad}", "Info");
                }
                catch (Exception ex)
                {
                    log.ReportLog($"RENDER ERROR: {ex.Message}", "Error");
                }
            }
            else
            {
                log.ReportLog("FAILURE: Logo not found in real directories.", "Warning");
            }
        }



        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.None)
            {
                RunTest_Click(PlayToggleButton, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.Shift)
            {
                AbortTest_Click(StopButton, new RoutedEventArgs());
                e.Handled = true;
            }
        }



        private void MainPanel_Loaded(object sender, RoutedEventArgs e)
        {
#if DEBUG
            // Debug-only diagnostics: creating automation peers is expensive, skip it in Release
            if (sender is not DataGrid dg) // ensures dg is non-null
                return;

            foreach (var item in dg.Items)
            {
                if (dg.ItemContainerGenerator.ContainerFromItem(item) is DataGridRow row)
                {
                    var rowPeer = UIElementAutomationPeer.CreatePeerForElement(row);
                    var rowRect = rowPeer?.GetBoundingRectangle();

                    System.Diagnostics.Debug.WriteLine(
                        $"Row {dg.ItemContainerGenerator.IndexFromContainer(row)} BoundingRectangle: {rowRect}, Visibility: {row.Visibility}");

                    foreach (var column in dg.Columns)
                    {
                        if (column.GetCellContent(row) is FrameworkElement cellContent)
                        {
                            var cellPeer = UIElementAutomationPeer.CreatePeerForElement(cellContent);
                            var cellRect = cellPeer?.GetBoundingRectangle();

                            System.Diagnostics.Debug.WriteLine(
                                $"  Cell in column {column.Header} BoundingRectangle: {cellRect}, Focusable: {cellContent.Focusable}");
                        }
                    }
                }
            }
#endif
        }



        public void ShowCustomPopup(string message)
        {
            // 1. Create an instance of your custom message box
            CustomMessageBox popup = new();

            // 2. Set the message content
            popup.CustomMessage = message;

            // 3. IMPORTANT: Set the owner to your main window (this)
            // This links the popup to your main window and keeps it on top.
            popup.Owner = this;

            // 4. Display the window as a modal dialog
            // ShowDialog() is blocking; it prevents interaction with the Owner window until closed.
            popup.ShowDialog();
        }



        private void InitializeMessageBusHandler()
        {
            if (testPlanModel != null)
            {
                // Assign the HandleMessageBusLog method directly to the MessageBus delegate.
                // This is possible because the method signature matches the delegate signature:
                // Action<DateTime, LogLevel, string, string>
                testPlanModel.MessageBus = HandleMessageBusLog;
            }
        }

        private void HandleMessageBusLog(DateTime timestamp, LogLevel level, string source, string rawMessage)
        {
            // 1. Format the line consistently
            string timeString = timestamp.ToString(@"HH\:mm\:ss\.fff ");
            string formattedLine = $"{timeString} {source,-21} {level.ToString().ToUpper(),-11} {rawMessage}";

            // 2. Queue the entry: history, filtering and display are handled in batches by the flush timer
            EnqueueLog(level, formattedLine);

            // 3. Send to the console reporter (can be outside the Dispatcher for performance)
            _consoleReporter.Report(level, formattedLine);
        }

        private void SetupLogging()
        {
            if (DataContext is not TestPlanModel model)
                return;

            // Stop EarlyLogListener (started in App.cs)
            if (App.EarlyLogListener != null)
            {
                OpenTap.Log.RemoveListener(App.EarlyLogListener);
                App.StopEarlyLogging();
            }

            // 1️⃣ Attach property changed handlers for status filters
            foreach (var f in model.StatusFilters)
                f.PropertyChanged -= StatusFilter_PropertyChanged;

            foreach (var f in model.StatusFilters)
                f.PropertyChanged += StatusFilter_PropertyChanged;

            // 2️⃣ Create GUI result listener
            _guiListener = new GuiResultListener(model.StatusFilters);

            // 3️⃣ Handle reported logs
            _guiListener.OnLogReported += (msg, levelString) =>
                EnqueueLog(ConvertStringToLogLevel(levelString), StripDateFromLogLine(msg.Replace(";", "")));

            // 4️⃣ Attach TAP result listener
            _tapListener = new TapResultListener(_guiListener, model.PlanSteps);
            OpenTap.Log.AddListener(_tapListener);

            // 5️⃣ Create GUI log listener
            _guiLogListener = new GuiLogListener(
                (msg, level) =>
                    EnqueueLog(ConvertStringToLogLevel(level), StripDateFromLogLine(msg.Replace(";", ""))),
                model.StatusFilters
            );

            OpenTap.Log.AddListener(_guiLogListener);

            // 6️⃣ Replay early logs
            var earlyLogs = EarlyLogBuffer.Flush();

            foreach (var (msg, level) in earlyLogs)
                _guiLogListener.AddEarlyLog(msg, level);

            _guiLogListener.ReplayEarlyLogs();

#if DEBUG
            Debug.WriteLine("✅ SetupLogging complete");
#endif
        }




        private void StatusFilter_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(StatusFilter.IsChecked))
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
#if DEBUG
                    Debug.WriteLine($"🔁RefreshLogDisplay triggered by {(sender as StatusFilter)?.Label} toggle");
#endif
                    RefreshLogDisplay();
                });
            }
        }

        private static string StripDateFromLogLine(string logLine)
        {
            // Check if logLine has a date prefix in "yyyy-MM-dd HH:mm:ss.fff " format
            if (logLine.Length >= 23 && logLine[10] == ' ')
                return logLine[11..]; // take substring from index 11 to end

            return logLine;
        }


        private bool ShouldDisplay(string level)
        {
            var filter = testPlanModel.StatusFilters
                .FirstOrDefault(f => string.Equals(f.Label, level, StringComparison.OrdinalIgnoreCase));
            return filter?.IsChecked ?? true;
        }

        // Thread-safe: can be called from any thread, never touches the UI
        private void EnqueueLog(LogLevel level, string text) => _pendingLogs.Enqueue((level, text));

        // UI thread only (called by the flush timer)
        private void FlushPendingLogs()
        {
            if (_pendingLogs.IsEmpty) return;

            var toShow = new List<(LogLevel Level, string Text)>();
            while (_pendingLogs.TryDequeue(out var item))
            {
                _allLogEntries.Add(item);
                if (ShouldDisplay(item.Level.ToString()))
                    toShow.Add(item);
            }

            // Keep the history bounded
            if (_allLogEntries.Count > MaxLogEntries)
                _allLogEntries.RemoveRange(0, _allLogEntries.Count - MaxLogEntries);

            AppendLines(toShow);
        }

        // One document insert, one redraw and one scroll for the whole batch
        private void AppendLines(List<(LogLevel Level, string Text)> lines)
        {
            if (lines.Count == 0) return;

            var doc = StatusBox.Document;
            int startOffset = doc.TextLength;

            var sb = new StringBuilder();
            foreach (var (_, text) in lines)
                sb.Append(text).Append(Environment.NewLine);
            doc.Insert(startOffset, sb.ToString());

            int offset = startOffset;
            foreach (var (level, text) in lines)
            {
                StatusColorizer.ColorLine(doc.GetLineByOffset(offset).LineNumber, GetBrushForLogLevel(level));
                offset += text.Length + Environment.NewLine.Length;
            }

            StatusBox.TextArea.TextView.Redraw();
            StatusBox.ScrollToEnd();
        }

        private void RefreshLogDisplay()
        {
            StatusBox.Clear();
            StatusColorizer.Clear();
            AppendLines(_allLogEntries.Where(e => ShouldDisplay(e.Level.ToString())).ToList());
        }


        private void SetLightTheme_Click(object sender, RoutedEventArgs e)
        {
            //  ApplyTheme("LightTheme.xaml");
            ToggleTheme(false);
        }

        private void SetDarkTheme_Click(object sender, RoutedEventArgs e)
        {
            //  ApplyTheme("DarkTheme.xaml");
            ToggleTheme(true);
        }

        private static void ToggleTheme(bool isDarkTheme)
        {
            var paletteHelper = new PaletteHelper();
            var theme = paletteHelper.GetTheme();

            theme.SetBaseTheme(isDarkTheme ? BaseTheme.Dark : BaseTheme.Light);
            paletteHelper.SetTheme(theme);

            // 🔐 Persist choice
            Settings.Default.IsDarkTheme = isDarkTheme;
            Settings.Default.Save();
        }


        private void OpenMenu_Click(object sender, RoutedEventArgs e)
        {
            // 1. Open the file selection dialog.
            var dlg = new OpenFileDialog
            {
                DefaultExt = ".TapPlan",
                Filter = "TestPlan (.TapPlan)|*.TapPlan"
            };

            if (dlg.ShowDialog() == true)
            {
                string fullPath = dlg.FileName;

                if (DataContext is TestPlanModel testPlanModel)
                {
                    // 2. Delegate the loading of the TestPlan and Settings to the dedicated method.
                    // This ensures centralized logic for handling settings and plan loading sequence.
                    LoadTestPlanFile(fullPath, testPlanModel);

                    // The Debug log is kept here to confirm the path was selected, 
                    // even if the file loading failed inside LoadTestPlanFile.
#if DEBUG
                    Debug.WriteLine($"TestPlanPath set to: {fullPath}");
#endif
                }
            }
        }


        private void SerialBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (DataContext is TestPlanModel testPlanModel && sender is TextBox tb)
            {
                testPlanModel.SerialNumber = tb.Text;
#if DEBUG
                Debug.WriteLine($"TestPlanModel SerialNumber set to: {testPlanModel.SerialNumber}");
#endif
            }
        }




        private bool _isRunning = false;

        private void AbortTest_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning && DataContext is TestPlanModel testPlanModel)
            {
                testPlanModel.AbortTestPlan();
                _isRunning = false;
                PlayToggleButton.IsChecked = false;
            }
        }

        private void RunTest_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning) return;

            if (DataContext is not TestPlanModel testPlanModel)
                return;

            if (!testPlanModel.IsPlanLoaded || testPlanModel.LoadedTestPlan == null)
            {
                AppendMessageToStatusBox("❌ Error: No test plan loaded.", Brushes.Red);
                return;
            }

            // Start each run with an empty log
            ClearLog();

            _isRunning = true;

            PlayToggleButton.IsChecked = true;
            PlayToggleButton.IsEnabled = false;
            StopButton.IsEnabled = true;

            if (_guiListener == null)
            {
                AppendMessageToStatusBox("❌ Internal error: GuiResultListener not initialized.", Brushes.Red);
                return;
            }

            // ------------------------------------------------
            // GUI-level listeners ONLY
            // ------------------------------------------------
            _stepResultListener = new StepResultListener(testPlanModel);

            var resultListeners = new List<ResultListener>
    {
        _tapListener!,
        _stepResultListener
    }.Where(l => l != null).ToList();

            // ------------------------------------------------
            // Prepare steps BEFORE execution
            // Removed to not expand test plan steps before execution
            // Was too intrusive for users who want to keep steps collapsed
            // ------------------------------------------------
            //      ExpandAllSteps(testPlanModel.PlanSteps);
            //      BuildFlatSteps(testPlanModel.PlanSteps);

            // ------------------------------------------------
            // Run test (CSV is added inside RunTestPlan)
            // ------------------------------------------------
            testPlanModel.RunTestPlan(resultListeners, () =>
            {
                _isRunning = false;
                PlayToggleButton.IsChecked = false;
                PlayToggleButton.IsEnabled = true;
                StopButton.IsEnabled = false;
            });
        }



        private void AppendMessageToStatusBox(string message, Brush color)
        {

            int offsetBeforeAppend = StatusBox.Document.TextLength;
            StatusBox.AppendText(message + Environment.NewLine);
            var line = StatusBox.Document.GetLineByOffset(offsetBeforeAppend);
            StatusColorizer.ColorLine(line.LineNumber, color ?? Brushes.Black);
            StatusBox.TextArea.TextView.Redraw();
            StatusBox.ScrollToEnd();
        }

        private void ExitMenu_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }


        private void RecentPlan_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.Tag is string fullPath)
            {
                if (System.IO.File.Exists(fullPath) && DataContext is TestPlanModel testPlanModel)
                {
                    // Single call to the centralized loading method
                    LoadTestPlanFile(fullPath, testPlanModel);
                }
                else
                {
                    ShowCustomPopup("Error: Testplan file not found. Verify Path");

                }
            }
        }

        private void LoadTestPlanFile(string fullPath, TestPlanModel testPlanModel)
        {
            if (Application.Current.MainWindow is not MainWindow mw || mw.GuiLogListener == null)
                return;

            var log = mw.GuiLogListener; // your GuiLogListener instance

            // --- Reset model state ---
            testPlanModel.SerialNumber = string.Empty;
            testPlanModel.TestPlanPath = fullPath;

            string appDir = AppContext.BaseDirectory;

            Directory.SetCurrentDirectory(appDir);
            log.ReportLog($"PATH: Working directory: {Environment.CurrentDirectory}", "Info");


            // --- Load TapSettings (optional, but validated) ---
            var settingsHelper = new LoadSettingHelper();
            string tapSettingsLoaded;

            try
            {
                tapSettingsLoaded = LoadSettingHelper.TryLoadTapSettings(fullPath, testPlanModel);

            }
            catch (FileNotFoundException ex)
            {
                log.ReportLog($"FAIL: Settings file not Found {fullPath}", "Info");
                ShowCustomPopup(ex.Message);
                testPlanModel.TestPlanPath = string.Empty;
                return;
            }

            if (!string.IsNullOrEmpty(tapSettingsLoaded))
                log.ReportLog($"SUCCESS: Settings file loaded {tapSettingsLoaded}", "Info");



            try
            {
                // --- Load Test Plan ---
                var plan = OpenTap.TestPlan.Load(fullPath);
                testPlanModel.LoadedTestPlan = plan;

                // --- Check DUT requirement ---
                bool requiresDut = PlanRequiresDut(plan);

                if (requiresDut && testPlanModel.Dut == null)
                {
                    ShowCustomPopup(
                        "This test plan requires a DUT, but no DUT is loaded.\n" +
                        "Please load a Settings file (.TapSettings)."
                    );
                }

                // --- Load steps into model ---
                testPlanModel.LoadStepInfo(plan);

                // --- Flatten steps for UI ---
                BuildFlatSteps(testPlanModel.PlanSteps);
                _tapListener?.RefreshStepLookup(testPlanModel.PlanSteps);

                // --- Update recent plans ---
                AddToRecentPlans(fullPath);

#if DEBUG
                Debug.WriteLine($"TestPlan Loaded: {fullPath}");
#endif
            }
            catch (OpenTap.TestPlan.PlanLoadException ex)
            {
                log.ReportLog($"FAIL: Missing plugins", "Info");
                string msg =
                    "Load Error: The testplan could not be loaded because required plugin(s) are missing.\n" +
                    "Please install missing plugin(s).\n\nDetails:\n" + ex.Message;

                ShowCustomPopup(msg);
                StatusBox.AppendText(msg + "\n");

                testPlanModel.TestPlanPath = string.Empty;
                testPlanModel.LoadedTestPlan = null;
            }
            catch (Exception ex)
            {
                log.ReportLog($"FAIL: Error while loading the test plan", "Info");
                string msg = $"Load Error: An unexpected error occurred while loading the test plan:\n{ex.Message}";
                ShowCustomPopup(msg);
                StatusBox.AppendText(msg + "\n");
            }
        }



        private static bool PlanRequiresDut(TestPlan plan)
        {
            foreach (var step in plan.Steps)
            {
                var props = step.GetType()
                                .GetProperties(BindingFlags.Instance | BindingFlags.Public);

                foreach (var prop in props)
                {
                    // Check if property type is Dut or derived
                    if (typeof(Dut).IsAssignableFrom(prop.PropertyType))
                        return true;
                }
            }
            return false;
        }




        private void LoadRecentTestPlans()
        {
            var saved = ConfigurationManager.AppSettings["RecentTestPlans"];

            RecentTestPlans.Clear();
            RecentMenu.Items.Clear();

            if (!string.IsNullOrEmpty(saved))
            {
                foreach (var plan in saved.Split(';'))
                {
                    if (System.IO.File.Exists(plan))
                    {
                        RecentTestPlans.Add(plan);

                        var item = new MenuItem
                        {
                            Header = Path.GetFileName(plan).Replace("_", "__"),
                            Tag = plan
                        };
                        item.Click += RecentPlan_Click;
                        RecentMenu.Items.Add(item);
                    }
                }
            }

            if (RecentMenu.Items.Count == 0)
            {
                RecentMenu.Items.Add(new MenuItem
                {
                    Header = "(No recent plans)",
                    IsEnabled = false
                });
            }
        }

        private void AddToRecentPlans(string planPath)
        {
            // Remove if exists (Remove does nothing if not found)
            RecentTestPlans.Remove(planPath);

            // Insert at top
            RecentTestPlans.Insert(0, planPath);

            // Keep only 5 items
            while (RecentTestPlans.Count > 5)
            {
                RecentTestPlans.RemoveAt(RecentTestPlans.Count - 1);
            }

            // Save to app settings
            var saved = string.Join(";", RecentTestPlans);
            var config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
            config.AppSettings.Settings.Remove("RecentTestPlans");
            config.AppSettings.Settings.Add("RecentTestPlans", saved);
            config.Save(ConfigurationSaveMode.Modified);
            ConfigurationManager.RefreshSection("appSettings");

            // Reload to update UI
            LoadRecentTestPlans();
        }




        private void OpenSettings_Click(object sender, RoutedEventArgs e)
        {
            // The DataContext check is not strictly needed here but ensures the model exists
            if (DataContext is TestPlanModel testPlanModel)
            {
                var dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Filter = "OpenTAP Settings (*.TapSettings)|*.TapSettings"
                };

                if (dlg.ShowDialog() == true)
                {
                    // Single call to the centralized loading method
                    LoadTapSettingsFile(dlg.FileName, testPlanModel);
                }
            }
        }

        private void RecentSettings_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.Tag is string fullPath)
            {
                // The file existence check is now inside the new LoadTapSettingsFile method
                if (DataContext is TestPlanModel testPlanModel)
                {
                    // Single call to the centralized loading method
                    LoadTapSettingsFile(fullPath, testPlanModel);
                }
            }
        }

        private void ClearLog_Click(object sender, RoutedEventArgs e) => ClearLog();

        // Used by the Clear Log menu and automatically when a test plan is started
        private void ClearLog()
        {
            // 0️⃣ Drop log lines still queued for the next UI flush
            while (_pendingLogs.TryDequeue(out _)) { }

            // 1️⃣ Clear the in-memory log list
            _allLogEntries.Clear();

            // 2️⃣ Clear text and colors from the editor
            StatusBox.Clear();
            StatusColorizer.Clear();

            if (DataContext is TestPlanModel vm)
                vm.ResetStatusFilterCounters();

            StatusBox.TextArea.TextView.Redraw();

        }



        /// <summary>
        /// Centralized method to load a TapSettings file and update the application state.
        /// </summary>
        private void LoadTapSettingsFile(string fullPath, TestPlanModel testPlanModel)
        {
            if (!System.IO.File.Exists(fullPath))
            {
                ShowCustomPopup("Error: Settings file not found");
                return;
            }

            try
            {
                // 1. Load the settings into the model
                testPlanModel.LoadTapSettings(fullPath);

                // 2. Update the recent list
                AddToRecentTestSettings(fullPath);

#if DEBUG
                Debug.WriteLine($"TapSettings Loaded: {fullPath}");
#endif
            }
            catch (Exception ex)
            {
                ShowCustomPopup($"Error: Failed to load settings: {ex.Message}");

            }
        }


        private void LoadRecentTestSettings()
        {
            RecentTestSettings.Clear();
            RecentSettings.Items.Clear();

            var saved = FTS_OperatorGUI.Settings.Default.RecentTestSettings;

            if (saved != null && saved.Count > 0)
            {
                foreach (var plan in saved)
                {
                    if (System.IO.File.Exists(plan))
                    {
                        RecentTestSettings.Add(plan);

                        var item = new MenuItem
                        {
                            Header = Path.GetFileName(plan).Replace("_", "__"),
                            Tag = plan
                        };
                        item.Click += RecentSettings_Click;
                        RecentSettings.Items.Add(item);
                    }
                }
            }

            if (RecentSettings.Items.Count == 0)
            {
                RecentSettings.Items.Add(new MenuItem
                {
                    Header = "(No recent Settings)",
                    IsEnabled = false
                });
            }
        }

        private void AddToRecentTestSettings(string setPath)
        {
            System.Collections.Specialized.StringCollection recent;

            // 1Safely load existing user-scoped settings
            try
            {
                recent = FTS_OperatorGUI.Settings.Default.RecentTestSettings ?? new System.Collections.Specialized.StringCollection();
            }
            catch (System.IO.FileNotFoundException)
            {
                // user.config file missing, create new collection
                recent = new System.Collections.Specialized.StringCollection();
            }

            // Remove and re-add the path if it exists
            if (recent.Contains(setPath))
                recent.Remove(setPath);

            recent.Insert(0, setPath);

            // Limit the collection to the last 5 entries
            while (recent.Count > 5)
                recent.RemoveAt(recent.Count - 1);

            // Save the updated list back to the settings
            FTS_OperatorGUI.Settings.Default.RecentTestSettings = recent;
            FTS_OperatorGUI.Settings.Default.Save();

            LoadRecentTestSettings();
        }

        private void ToggleExpand_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is StepInfo step && step.IsParent)
            {
                step.IsExpanded = !step.IsExpanded;
                BuildFlatSteps(OriginalRootSteps); // Ensure you have this method and collection defined
            }
        }
        private void BuildFlatSteps(IEnumerable<StepInfo> rootSteps)
        {
            OriginalRootSteps = new ObservableCollection<StepInfo>(rootSteps);

            if (DataContext is TestPlanModel model)
            {
                model.FlatSteps.Clear();

                foreach (var step in FlattenSteps(OriginalRootSteps))
                {
                    model.FlatSteps.Add(step);
                }
            }
        }

        private static LogLevel ConvertStringToLogLevel(string? levelString)
        {
            // Handle null or empty input safely
            if (string.IsNullOrEmpty(levelString))
                return LogLevel.Info; // Default safe level

            // Attempt to parse the string into the LogLevel enum.
            // Use IgnoreCase and return LogLevel.Info as a safe default if parsing fails.
            if (Enum.TryParse<LogLevel>(levelString, true, out LogLevel level))
            {
                return level;
            }
            return LogLevel.Info; // Default safe level
        }

        private static IEnumerable<StepInfo> FlattenSteps(IEnumerable<StepInfo> steps, int level = 0)
        {
            foreach (var step in steps)
            {
                step.Level = level;
                step.IsVisible = true;
                yield return step;

                if (step.IsExpanded && step.Children != null)
                {
                    foreach (var child in FlattenSteps(step.Children, level + 1))
                    {
                        yield return child;
                    }
                }
                else if (step.Children != null)
                {
                    foreach (var child in step.Children)
                    {
                        child.Level = level + 1;
                        child.IsVisible = false;
                        yield return child;
                    }
                }
            }
        }


        private static void ExpandAllSteps(IEnumerable<StepInfo> steps)
        {
            foreach (var step in steps)
            {
                step.IsExpanded = true;

                if (step.Children != null && step.Children.Any())
                {
                    ExpandAllSteps(step.Children);
                }
            }
        }


        private static SolidColorBrush GetBrushForLogLevel(LogLevel level)
        {
            return level switch
            {
                // Verdict states
                LogLevel.Pass => System.Windows.Media.Brushes.MediumSeaGreen,
                LogLevel.Fail => System.Windows.Media.Brushes.OrangeRed,
                LogLevel.Abort => System.Windows.Media.Brushes.Black,
                LogLevel.Summary => System.Windows.Media.Brushes.Peru,

                // Standard Log levels
                LogLevel.Error => System.Windows.Media.Brushes.Red,
                LogLevel.Warning => System.Windows.Media.Brushes.Orange,
                LogLevel.Debug => System.Windows.Media.Brushes.DimGray,
                LogLevel.Info => System.Windows.Media.Brushes.CornflowerBlue,

                _ => System.Windows.Media.Brushes.DarkKhaki
            };
        }

        private void MenuItem_Click(object sender, RoutedEventArgs e)
        {
            // Checks the type but throws away the result
            if (sender is not MenuItem) return;

            // Or using the discard symbol:
            if (sender is not MenuItem _) return;
        }
    }

    public class LevelToIndentConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {

            if (value is int level)
            {
                // Indent horizontally by (level × 20) pixels
                return new Thickness(level * 20, 0, 0, 0);
            }

            return new Thickness(0);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }



    public class BoolToVis : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is bool b && b ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class BindingProxy : Freezable
    {
        protected override Freezable CreateInstanceCore() => new BindingProxy();

        public object Data
        {
            get => GetValue(DataProperty);
            set => SetValue(DataProperty, value);
        }

        public static readonly DependencyProperty DataProperty =
            DependencyProperty.Register("Data", typeof(object), typeof(BindingProxy), new UIPropertyMetadata(null));
    }

    class LineColorizer : DocumentColorizingTransformer
    {
        private readonly Dictionary<int, Brush> _lineColors = new();

        public void ColorLine(int lineNumber, Brush color)
        {
            _lineColors[lineNumber] = color;
        }

        public void Clear() => _lineColors.Clear();

        protected override void ColorizeLine(DocumentLine line)
        {
            Brush color = _lineColors.TryGetValue(line.LineNumber, out Brush? c) && c != null
                          ? c
                          : Brushes.Black; // fallback color

            ChangeLinePart(line.Offset, line.EndOffset, element =>
            {
                element.TextRunProperties.SetForegroundBrush(color);
            });
        }




        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // Not implemented here; can be used if you need to convert back to a boolean.
            throw new NotImplementedException();
        }
    }

}