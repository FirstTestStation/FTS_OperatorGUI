using FTS_OperatorGUI;
using FTS_OperatorGUI.Controls;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;
using OpenTap;
using OpenTap.Diagnostic;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using static System.Net.WebRequestMethods;

namespace FTS_OperatorGUI
{
    public partial class MainWindow : Window
    {
        public static MainWindow Instance { get; private set; }
        private bool isDarkMode = false;
        public ObservableCollection<string> RecentTestPlans { get; set; } = new ObservableCollection<string>();
        public ObservableCollection<string> RecentTestSettings { get; set; } = new ObservableCollection<string>();
        // Store the original hierarchical step collection
        private ObservableCollection<StepInfo> OriginalRootSteps = new ObservableCollection<StepInfo>();

        private readonly List<(string Level, string Message)> _allLogEntries = new();
        private TestPlanModel testPlanModel;
        private GuiResultListener _guiListener;
        private GuiLogListener _guiLogListener;
        private TapResultListener _tapListener;
        private StepResultListener _stepResultListener;
        private LineColorizer StatusColorizer;
        public string CurrentSerialNumber => testPlanModel?.SerialNumber;


     
            public MainWindow()
        {
            InitializeComponent();


            // Example: Use assembly version from project properties
            var version = System.Reflection.Assembly.GetExecutingAssembly()
                             .GetName().Version?.ToString();

            this.Title = $"Operator GUI v{version}";

            LoadRecentTestPlans(); LoadRecentTestSettings();

            testPlanModel = new TestPlanModel
            {
                PlanVerdict = OpenTap.Verdict.Inconclusive
            };

            this.DataContext = testPlanModel;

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


            OpenTap.UserInput.SetInterface(new FTS_OperatorGUI.Services.WpfUserInput());
            System.Diagnostics.Debug.WriteLine("UserInput.Interface = " + OpenTap.UserInput.GetInterface()?.GetType().Name);
    
            SetupLogging();
        }

        public void ShowCustomPopup(string message)
        {
            // 1. Create an instance of your custom message box
            CustomMessageBox popup = new CustomMessageBox();

            // 2. Set the message content
            popup.CustomMessage = message;

            // 3. IMPORTANT: Set the owner to your main window (this)
            // This links the popup to your main window and keeps it on top.
            popup.Owner = this;

            // 4. Display the window as a modal dialog
            // ShowDialog() is blocking; it prevents interaction with the Owner window until closed.
            popup.ShowDialog();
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

            _guiListener.OnLogReported += (msg, level) =>
            {
                string clnMessage = msg.Replace(";", "");
                string msgTimeOnly = StripDateFromLogLine(clnMessage);
                _allLogEntries.Add((level, msgTimeOnly));

                if (ShouldDisplay(level))
                {
                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"Report called: level={level}, message={msgTimeOnly}");

                    AppendMessageToStatusBox(msgTimeOnly, GetBrushForLogLevel(level));
                }
            };

            _tapListener = new TapResultListener(_guiListener, testPlanModel.PlanSteps);
             OpenTap.Log.AddListener(_tapListener);

            _guiLogListener = new GuiLogListener(
                (msgWithFullDate, level) =>
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        string cleanMessage = msgWithFullDate.Replace(";", "");
                        string msgWithTimeOnly = StripDateFromLogLine(cleanMessage);
                        _allLogEntries.Add((level, msgWithTimeOnly));

                        if (ShouldDisplay(level))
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

        private void StatusFilter_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(StatusFilter.IsChecked))
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"🔁 RefreshLogDisplay triggered by {(sender as StatusFilter)?.Label} toggle");
                    RefreshLogDisplay();
                });
            }
        }

        private string StripDateFromLogLine(string logLine)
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
                if (ShouldDisplay(level))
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

        private void ToggleTheme(bool isDarkTheme)
        {
            var paletteHelper = new PaletteHelper();
            var theme = paletteHelper.GetTheme();
            theme.SetBaseTheme(isDarkTheme ? BaseTheme.Dark : BaseTheme.Light);
            paletteHelper.SetTheme(theme);
        }

        private void OpenMenu_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                DefaultExt = ".TapPlan",
                Filter = "Test Plan (.TapPlan)|*.TapPlan"
            };

            if (dlg.ShowDialog() == true)
            {
                string file = dlg.FileName;

                if (DataContext is TestPlanModel testPlanModel)
                {
                    testPlanModel.TestPlanPath = file;

                    try
                    {
                        var plan = TestPlan.Load(file);
                        testPlanModel.LoadedTestPlan = plan;
                    }
                    // Replace 'SourceException' with 'TestPlan.PlanLoadException' in the catch block
                    catch (TestPlan.PlanLoadException srcEx)
                    {
                        ShowCustomPopup($"Load Error:The test plan could not be loaded because required plugin(s) are missing.\n\nDetails:\n{srcEx.Message}");
                    }



                    testPlanModel.LoadStepInfo();
                    BuildFlatSteps(testPlanModel.PlanSteps);
                    _tapListener.RefreshStepLookup(testPlanModel.PlanSteps);

                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"TestPlanPath set to: {file}");

                    AddToRecentPlans(file);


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

            var stepResultListener = new StepResultListener(testPlanModel);

            var resultListeners = new List<ResultListener>
            {
                _tapListener,
                stepResultListener,
            };

            // 👇 Expand all steps and rebuild the flat list BEFORE running the test
            if (testPlanModel.LoadedTestPlan != null)
            {

                ExpandAllSteps(testPlanModel.PlanSteps);
                BuildFlatSteps(testPlanModel.PlanSteps);
            }


            testPlanModel.RunTestPlan(resultListeners, () =>
            {
                _isRunning = false;
                PlayToggleButton.IsChecked = false;
                PlayToggleButton.IsEnabled = true;
                StopButton.IsEnabled = false;
                testPlanModel.MessageBus = (msg, color) =>
                {
                    AppendMessageToStatusBox(msg, color);
                };
            });
        }

        private void StatusBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            (sender as TextBox)?.ScrollToEnd();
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
            // ... (Steps 1 & 2 remain the same)
            testPlanModel.TestPlanPath = fullPath;

            var helper = new LoadSettingHelper();
            string SettingPath = helper.ExtractSettingsFileFromTapPlan(fullPath);

            // --- Check for and Load TapSettings ---
            if (!string.IsNullOrEmpty(SettingPath))
            {
                string planDir = Path.GetDirectoryName(fullPath);
                string fullSettingPath;

                // Step 1: Check if SettingPath itself points to a valid file
                if (System.IO.File.Exists(SettingPath))
                {
                    fullSettingPath = SettingPath;
                }
                // Step 2: Otherwise, check if it's relative to the plan directory
                else
                {
                    string settingFileName = Path.GetFileName(SettingPath);
                    fullSettingPath = Path.Combine(planDir, settingFileName);
                }

                // Step 3: Load if the final path exists
                if (System.IO.File.Exists(fullSettingPath))
                {
                    testPlanModel.LoadTapSettings(fullSettingPath);
                }
                else
                {
                    ShowCustomPopup("Settings File (.TapSettings) is not included in the test plan. Please load the setting file first to prevent execution errors.");
                    return;
                }
            }


                // 👇 The simplified check: If Dut is NOT null, settings are loaded, skip popup. 👇
                if (testPlanModel.Dut == null)
                {
                    ShowCustomPopup("Settings File (.TapSettings) is not included in the test plan. Please load the setting file first to prevent execution errors.");
                    return;
                }
                // If testPlanModel.Dut is NOT null, it means settings were loaded 
                // via a button click prior to this, so we skip the popup.
            


            try
            {
                // 2. Core loading call
                var plan = OpenTap.TestPlan.Load(fullPath);
                testPlanModel.LoadedTestPlan = plan;

                // 3. Post-load model updates
                testPlanModel.LoadStepInfo();
                BuildFlatSteps(testPlanModel.PlanSteps);
                _tapListener.RefreshStepLookup(testPlanModel.PlanSteps);

                // 4. Update recent plans list
                AddToRecentPlans(fullPath);

                if (AppSettings.EnableDebugLog)
                    Debug.WriteLine($"Test Plan Loaded: {fullPath}");
            }
            // 5. Specific error handling for OpenTAP loading issues
            catch (OpenTap.TestPlan.PlanLoadException srcEx)
            {
                ShowCustomPopup("Load Error: The test plan could not be loaded because required plugin(s) are missing.\n\nDetails:\n" + srcEx.Message);
                // Optional: Clear the plan path if loading failed.
                testPlanModel.TestPlanPath = null;
                testPlanModel.LoadedTestPlan = null;
            }
            catch (Exception ex)
            {
                // General error fallback
                ShowCustomPopup($"Load Error: An unexpected error occurred while loading the test plan:\n{ex.Message} ");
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
                ShowCustomPopup($"Error: Failed to load settings: { ex.Message}");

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

            // 1️⃣ Safely load existing user-scoped settings
            try
            {
                recent = FTS_OperatorGUI.Settings.Default.RecentTestSettings;
                if (recent == null)
                    recent = new System.Collections.Specialized.StringCollection();
            }
            catch (System.IO.FileNotFoundException)
            {
                // user.config file missing, create new collection
                recent = new System.Collections.Specialized.StringCollection();
            }

          
            if (recent.Contains(setPath))
                recent.Remove(setPath);

        
            recent.Insert(0, setPath);

            while (recent.Count > 5)
                recent.RemoveAt(recent.Count - 1);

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


        private IEnumerable<StepInfo> FlattenSteps(IEnumerable<StepInfo> steps, int level = 0)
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


        private void ExpandAllSteps(IEnumerable<StepInfo> steps)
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


        private Brush GetBrushForLogLevel(string level)
        {
            return level.ToUpperInvariant() switch
            {
                "PASS" => Brushes.MediumSeaGreen,
                "FAIL" => Brushes.OrangeRed,
                "ABORT" => Brushes.Gold,
                "ERROR" => Brushes.Red,
                "WARNING" => Brushes.Orange,
                "DEBUG" => Brushes.DarkGray,
                "INFO" => Brushes.CornflowerBlue,
                _ => Brushes.DarkKhaki
            };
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
            if (_lineColors.TryGetValue(line.LineNumber, out Brush color))
            {
                ChangeLinePart(line.Offset, line.EndOffset, element =>
                {
                    element.TextRunProperties.SetForegroundBrush(color);
                });
            }
        }
    }
    public class VerdictToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null)
                return Brushes.Gray;  // Not run

            if (value is bool passed)
                return passed ? Brushes.Green : Brushes.Red;

            return Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

  

    }

