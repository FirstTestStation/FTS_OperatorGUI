using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;
using OpenTap;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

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
        public string? CurrentSerialNumber => testPlanModel?.SerialNumber;



            public MainWindow()
            {
                Instance = this;

                testPlanModel = new TestPlanModel
                {
                    PlanVerdict = OpenTap.Verdict.Inconclusive
                };

                this.DataContext = testPlanModel;

                InitializeComponent();

            SetLogo("logo.png");

            // Example: Use assembly version from project properties
            var version = System.Reflection.Assembly.GetExecutingAssembly()
                                 .GetName().Version?.ToString();
                this.Title = $"Operator GUI v{version}";

                LoadRecentTestPlans();
                LoadRecentTestSettings();

                StatusColorizer = new LineColorizer();
                StatusBox.TextArea.TextView.LineTransformers.Add(StatusColorizer);

                // Create a filtered view of PlanSteps to show only visible items
                var collectionView = CollectionViewSource.GetDefaultView(testPlanModel.PlanSteps);
                collectionView.Filter = (item) =>
                {
                    if (item is StepInfo step)
                        return step.IsVisible;
                    return true;
                };

                OpenTap.UserInput.SetInterface(new FTS_OperatorGUI.WpfUserInput());
                System.Diagnostics.Debug.WriteLine("UserInput.Interface = " + OpenTap.UserInput.GetInterface()?.GetType().Name);

                InitializeMessageBusHandler();
                SetupLogging();

                // Listen for key presses
                this.PreviewKeyDown += MainWindow_PreviewKeyDown;

                // 🔑 Subscribe to FlatSteps changes so we can scroll when Passed changes
                testPlanModel.FlatSteps.CollectionChanged += FlatSteps_CollectionChanged;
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

        public void SetLogo(string fileName)
        {
            string filePath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Assets",
                "Images",
                fileName
            );

            BitmapImage bitmap = new BitmapImage();

            try
            {
                bitmap.BeginInit();

                if (File.Exists(filePath))
                {
                    bitmap.UriSource = new Uri(filePath, UriKind.Absolute);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                }
                else
                {
                    bitmap.UriSource = new Uri("pack://application:,,,/Assets/Images/logo.png");
                }

                bitmap.EndInit();

                LogoImage.Source = bitmap;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to load logo: {ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }


        private void Step_PropertyChanged(object? sender, PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(StepInfo.Passed))
                {
                    var step = sender as StepInfo;
                    if (step != null)
                    {
                        MainPanel.UpdateLayout();
                        MainPanel.ScrollIntoView(step);
                    }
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
            if (sender is not DataGrid dg) // ✅ ensures dg is non-null
                return;

            foreach (var item in dg.Items)
            {
                var row = dg.ItemContainerGenerator.ContainerFromItem(item) as DataGridRow;
                if (row != null)
                {
                    var rowPeer = UIElementAutomationPeer.CreatePeerForElement(row);
                    var rowRect = rowPeer?.GetBoundingRectangle();

                    System.Diagnostics.Debug.WriteLine(
                        $"Row {dg.ItemContainerGenerator.IndexFromContainer(row)} BoundingRectangle: {rowRect}, Visibility: {row.Visibility}");

                    foreach (var column in dg.Columns)
                    {
                        var cellContent = column.GetCellContent(row);
                        if (cellContent != null)
                        {
                            var cellPeer = UIElementAutomationPeer.CreatePeerForElement(cellContent);
                            var cellRect = cellPeer?.GetBoundingRectangle();

                            System.Diagnostics.Debug.WriteLine(
                                $"  Cell in column {column.Header} BoundingRectangle: {cellRect}, Focusable: {cellContent.Focusable}");
                        }
                    }
                }
            }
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

        public static bool IsCsvPluginInstalled()
        {
            // Get all loaded OpenTAP plugins
            var plugins = PluginManager.GetAllPlugins();

            // CSV plugin is named "CSV"
            return plugins.Any(p => p.Name.Equals("CSV", StringComparison.OrdinalIgnoreCase));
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

            // 2. Wrap all storage and UI updates in the Dispatcher
            Application.Current.Dispatcher.Invoke(() =>
            {
                // Store the new entry in the history list
                _allLogEntries.Add((level, formattedLine));

                // Check filtering logic before displaying
                if (ShouldDisplay(level.ToString()))
                {
                    System.Windows.Media.Brush color = GetBrushForLogLevel(level);
                    // Append the message to the live StatusBox
                    AppendMessageToStatusBox(formattedLine, color);
                }

                // Ensure the StatusBox scrolls to show the latest entry
                StatusBox.ScrollToEnd();
            });

            // 3. Send to the console reporter (can be outside the Dispatcher for performance)
            _consoleReporter.Report(level, formattedLine);
        }

        private void SetupLogging()
        {
            if (DataContext is not TestPlanModel model)
                return;

            foreach (var f in model.StatusFilters)
                f.PropertyChanged -= StatusFilter_PropertyChanged;

            foreach (var filter in model.StatusFilters)
                filter.PropertyChanged += StatusFilter_PropertyChanged;

            _guiListener = new GuiResultListener(testPlanModel.StatusFilters);


            if (AppSettings.EnableDebugLog)
                Debug.WriteLine($"[MainWindow] _guiListener hash: {_guiListener.GetHashCode()}");

            _guiListener.OnLogReported += (msg, levelString) =>
            {
                LogLevel level = ConvertStringToLogLevel(levelString);
                string clnMessage = msg.Replace(";", "");
                string msgTimeOnly = StripDateFromLogLine(clnMessage);
                _allLogEntries.Add((level, msgTimeOnly));

                if (ShouldDisplay(level.ToString()))
                {
                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"Report called: level={level}, message={msgTimeOnly}");

                    AppendMessageToStatusBox(msgTimeOnly, GetBrushForLogLevel(level));
                }
            };

            _tapListener = new TapResultListener(_guiListener, testPlanModel.PlanSteps);
            OpenTap.Log.AddListener(_tapListener);

            _guiLogListener = new GuiLogListener(
                (msgWithFullDate, levelString) =>
                {

                    Application.Current.Dispatcher.Invoke(() =>
                    {

                        LogLevel level = ConvertStringToLogLevel(levelString);
                        string cleanMessage = msgWithFullDate.Replace(";", "");
                        string msgWithTimeOnly = StripDateFromLogLine(cleanMessage);
                        _allLogEntries.Add((level, msgWithTimeOnly));

                        if (ShouldDisplay(level.ToString()))
                        {
                            AppendMessageToStatusBox(msgWithTimeOnly, GetBrushForLogLevel(level));
                        }
                    });
                },
                model.StatusFilters
            );

            OpenTap.Log.AddListener(_guiLogListener);
            if (AppSettings.EnableDebugLog)
                Debug.WriteLine("✅ SetupLogging complete");
        }



        private void StatusFilter_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(StatusFilter.IsChecked))
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"🔁RefreshLogDisplay triggered by {(sender as StatusFilter)?.Label} toggle");
                    RefreshLogDisplay();
                });
            }
        }

        private static string StripDateFromLogLine(string logLine)
        {
            if (logLine.Length >= 23 && logLine[10] == ' ')
                return logLine.Substring(11);
            return logLine;
        }

        private bool ShouldDisplay(string level)
        {
            var filter = testPlanModel.StatusFilters
                .FirstOrDefault(f => string.Equals(f.Label, level, StringComparison.OrdinalIgnoreCase));
            return filter?.IsChecked ?? true;
        }

        private void RefreshLogDisplay()
        {
            StatusBox.Clear();
            StatusColorizer.Clear();

            foreach (var (level, message) in _allLogEntries)
            {
                if (ShouldDisplay(level.ToString()))
                {
                    int offsetBeforeAppend = StatusBox.Document.TextLength;
                    StatusBox.AppendText(message + Environment.NewLine);
                    var line = StatusBox.Document.GetLineByOffset(offsetBeforeAppend);
                    StatusColorizer.ColorLine(line.LineNumber, GetBrushForLogLevel(level));
                }
            }

            StatusBox.TextArea.TextView.Redraw();
            StatusBox.ScrollToEnd();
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
                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"TestPlanPath set to: {fullPath}");
                }
            }
        }


        private void SerialBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (DataContext is TestPlanModel testPlanModel && sender is TextBox tb)
            {
                testPlanModel.SerialNumber = tb.Text;
                Debug.WriteLine($"TestPlanModel SerialNumber set to: {testPlanModel.SerialNumber}");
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

            _isRunning = true;

            PlayToggleButton.IsChecked = true;
            PlayToggleButton.IsEnabled = false;
            StopButton.IsEnabled = true;

            if (_guiListener == null)
            {
                AppendMessageToStatusBox("❌ Internal error: GuiResultListener not initialized.", Brushes.Red);
                return;
            }

            _stepResultListener = new StepResultListener(testPlanModel);

            var resultListeners = new List<ResultListener>
            {
                _tapListener!,
                _stepResultListener
            }.Where(x => x != null).ToList();



            // Add optional plugin-based listeners (e.g., CSV)
            try
            {
                var optionalListeners = ResultListenerHelper.ConfigureResultListeners();
                foreach (var listener in optionalListeners)
                {
                    // Avoid duplicates of the same type
                    if (!resultListeners.Any(l => l.GetType() == listener.GetType()))
                    {
                        resultListeners.Add(listener);
                        //  AppendMessageToStatusBox($"🧩 Added plugin listener: {listener.GetType().Name}", Brushes.DarkCyan);
                    }
                }
            }
            catch (Exception ex)
            {
                AppendMessageToStatusBox($"⚠️ Failed to load extra listeners: {ex.Message}", Brushes.OrangeRed);
            }

            // 👇 Expand all steps and rebuild the flat list BEFORE running the test
            if (testPlanModel.LoadedTestPlan != null)
            {
                ExpandAllSteps(testPlanModel.PlanSteps);
                BuildFlatSteps(testPlanModel.PlanSteps);
            }



            // 👇 Run the plan with all active listeners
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
            // --- Store test plan path ---
            testPlanModel.TestPlanPath = fullPath;

            // --- Extract .TapSettings path from the plan ---
            var helper = new LoadSettingHelper();
            string? settingPath = helper.ExtractSettingsFileFromTapPlan(fullPath);

            if (!string.IsNullOrEmpty(settingPath))
            {
                string planDir = Path.GetDirectoryName(fullPath) ?? string.Empty;
                if (string.IsNullOrEmpty(planDir))
                {
                    ShowCustomPopup($"Unable to determine plan directory for path: {fullPath}");
                    return;
                }

                string fullSettingPath = System.IO.File.Exists(settingPath)
                    ? settingPath
                    : Path.Combine(planDir, Path.GetFileName(settingPath));

                if (System.IO.File.Exists(fullSettingPath))
                {
                    testPlanModel.LoadTapSettings(fullSettingPath);
                }
                else
                {
                    ShowCustomPopup("Settings File (.TapSettings) is missing. Please load it first to prevent execution errors.");
                    testPlanModel.TestPlanPath = string.Empty;
                    return;
                }
            }

            // --- Check if DUT is loaded ---
            if (testPlanModel.Dut == null)
            {
                ShowCustomPopup("Settings File (.TapSettings) is not loaded. Please load it first.");
                testPlanModel.TestPlanPath = string.Empty;
                return;
            }

            try
            {
                // --- Load the test plan (this can throw if plugins are missing) ---
                var plan = OpenTap.TestPlan.Load(fullPath);
                testPlanModel.LoadedTestPlan = plan;

                // --- Load hierarchical steps into the model ---
                testPlanModel.LoadStepInfo();

                // --- Flatten steps for UI ---
                BuildFlatSteps(testPlanModel.PlanSteps);
                _tapListener?.RefreshStepLookup(testPlanModel.PlanSteps);

           
                // --- Update recent plans list ---
                AddToRecentPlans(fullPath);

                if (AppSettings.EnableDebugLog)
                    Debug.WriteLine($"TestPlan Loaded: {fullPath}");
            }
            catch (OpenTap.TestPlan.PlanLoadException ex)
            {
                // First, show the generic error message
                string msg = "Load Error: The testplan could not be loaded because required plugin(s) are missing.\nPlease install missing plugin\n\n" +
                             "Details:\n" + ex.Message;
                ShowCustomPopup(msg);
                StatusBox.AppendText(msg + "\n");
                testPlanModel.TestPlanPath = string.Empty;
                testPlanModel.LoadedTestPlan = null;
            }

            catch (Exception ex)
            {
                // --- Unexpected errors ---
                string msg = $"Load Error: An unexpected error occurred while loading the test plan:\n{ex.Message}";
                ShowCustomPopup(msg);
                StatusBox.AppendText(msg + "\n");
            }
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
                            Header = Path.GetFileName(plan),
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
            if (RecentTestPlans.Contains(planPath))
            {
                RecentTestPlans.Remove(planPath);
            }

            RecentTestPlans.Insert(0, planPath);

            while (RecentTestPlans.Count > 5)
            {
                RecentTestPlans.RemoveAt(RecentTestPlans.Count - 1);
            }

            var saved = string.Join(";", RecentTestPlans);
            Configuration config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
            config.AppSettings.Settings.Remove("RecentTestPlans");
            config.AppSettings.Settings.Add("RecentTestPlans", saved);
            config.Save(ConfigurationSaveMode.Modified);
            ConfigurationManager.RefreshSection("appSettings");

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

        private void ClearLog_Click(object sender, RoutedEventArgs e)
        {
            // 1️⃣ Clear the in-memory log list
            _allLogEntries.Clear();

            // 2️⃣ Clear text and colors from the editor
            StatusBox.Clear();
            StatusColorizer.Clear();

            if (DataContext is TestPlanModel vm)
                vm.ResetStatusFilterCounters();

            StatusBox.TextArea.TextView.Redraw();

        }

      
        private void InstallPlugin_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "TAPPackage (*.TapPackage)|*.TapPackage",
                Multiselect = true
            };

            if (dlg.ShowDialog() == true)
            {
                foreach (var file in dlg.FileNames)
                {
                    RunTapCommand($"package install \"{file}\"");
                }
            }
        }


        private void RemovePlugin_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "TAPPackage (*.TapPackage)|*.TapPackage",
                Multiselect = true
            };

            if (dlg.ShowDialog() != true) return;

            foreach (var file in dlg.FileNames)
            {
                string packageId = Path.GetFileNameWithoutExtension(file);
                RunTapCommand($"package uninstall {packageId}", sendZeroOnPrompt: true);
            }
        }



        private async void RunTapCommand(string arguments, bool sendZeroOnPrompt = false)
        {
            string tapPath = @"tap.exe";

            if (!File.Exists(tapPath))
            {
                ShowCustomPopup($"tap.exe not found at:\n{tapPath}\nPlease install OpenTAP or update the path.");
                return;
            }

            StatusBox.AppendText($"Starting: tap {arguments} ...\n");
            StatusBox.ScrollToEnd();

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = tapPath,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    RedirectStandardInput = true,  // needed to send "0"
                    CreateNoWindow = true
                };

                using var process = new Process { StartInfo = psi };

                process.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        Dispatcher.Invoke(() =>
                        {
                            StatusBox.AppendText(e.Data + Environment.NewLine);
                            StatusBox.ScrollToEnd();
                        });
                    }
                };

                process.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        Dispatcher.Invoke(() =>
                        {
                            StatusBox.AppendText("ERROR: " + e.Data + Environment.NewLine);
                            StatusBox.ScrollToEnd();
                        });
                    }
                };

                process.Start();

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                // If we want to send "0" immediately to stdin
                if (sendZeroOnPrompt)
                {
                    await Task.Delay(100); // give TAP time to start reading input
                    process.StandardInput.WriteLine("0");
                    process.StandardInput.Flush();
                }

                await Task.Run(() => process.WaitForExit());

                Dispatcher.Invoke(() =>
                {
                    StatusBox.AppendText($"Finished: tap {arguments}\n\n");
                    StatusBox.ScrollToEnd();
                });
            }
            catch (Exception ex)
            {
                ShowCustomPopup($"Failed to execute tap command:\n{ex.Message}");
            }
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

                if (AppSettings.EnableDebugLog)
                    Debug.WriteLine($"TapSettings Loaded: {fullPath}");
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
                            Header = Path.GetFileName(plan),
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
            var menuItem = sender as MenuItem;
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
    }

    public class VerdictToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // If the value is null, return a neutral color (e.g., gray)
            if (value == null)
                return Brushes.Gray;  // Not run or verdict not set yet

            // If the value is of type bool (i.e., test passed or failed)
            if (value is bool passed)
            {
                return passed ? Brushes.Green : Brushes.Red; // Green for passed, Red for failed
            }

            // Optional: handle other types or cases if needed
            return Brushes.Blue; // Default color if not handled
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // Not implemented here; can be used if you need to convert back to a boolean.
            throw new NotImplementedException();
        }
    }

}

