using FTS_OperatorGUI;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using ICSharpCode.AvalonEdit.Rendering;
using MaterialDesignThemes.Wpf; // Add this namespace
using Microsoft.Win32;
using OpenTap;
using OpenTap.Diagnostic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading; // Add this namespace






namespace FTS_OperatorGUI
{
    public partial class MainWindow : Window
    {
        private bool isDarkMode = false;
        public ObservableCollection<string> RecentTestPlans { get; set; } = new ObservableCollection<string>();


        private readonly List<(string Level, string Message)> _allLogEntries = new();
        private TestPlanModel testPlanModel;
        private GuiResultListener _guiListener;
        private GuiLogListener _guiLogListener;
        private TapResultListener _tapListener;
        private StepResultListener _stepResultListener;
        private LineColorizer StatusColorizer;


        public MainWindow()
        {
            InitializeComponent();
            // Connect to session logs (async)

     //       StatusBox.Document.PageWidth = 3000;

            LoadRecentTestPlans();

            // ✅ Create and store the model
            testPlanModel = new TestPlanModel
            {
                PlanVerdict = OpenTap.Verdict.Inconclusive
            };

            // ✅ Use the same model for data binding
            DataContext = testPlanModel;


            StatusColorizer = new LineColorizer();
            StatusBox.TextArea.TextView.LineTransformers.Add(StatusColorizer);



            SetupLogging();
        }


        private void SetupLogging()
        {

            if (DataContext is not TestPlanModel model)
                return;

            foreach (var f in model.StatusFilters)
                f.PropertyChanged -= StatusFilter_PropertyChanged;

            foreach (var filter in model.StatusFilters)
                filter.PropertyChanged += StatusFilter_PropertyChanged;

            // ✅ Now that StatusFilters exist, create the GuiResultListener with filters
            _guiListener = new GuiResultListener(testPlanModel.StatusFilters);
            if (AppSettings.EnableDebugLog)
                Debug.WriteLine($"[MainWindow] _guiListener hash: {_guiListener.GetHashCode()}");

          
            // ✅ Subscribe to GuiResultListener event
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

            // ✅ Create and register TapResultListener
            Debug.WriteLine($"PlanSteps count: {testPlanModel.PlanSteps?.Count ?? 0}");
            _tapListener = new TapResultListener(_guiListener, testPlanModel.PlanSteps);
            OpenTap.Log.AddListener(_tapListener);


            // ✅ Create and register GuiLogListener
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



        // Handler that triggers when a filter checkbox toggles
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
            // Input: "2025-07-09 10:34:56.789 ; Source ; Level ; Message"
            // Output: "10:34:56.789 ; Source ; Level ; Message"
            if (logLine.Length >= 23 && logLine[10] == ' ') // sanity check
                return logLine.Substring(11); // remove "yyyy-MM-dd "

            return logLine; // fallback
        }




        private bool ShouldDisplay(string level)
        {
            var filter = testPlanModel.StatusFilters
                .FirstOrDefault(f => string.Equals(f.Label, level, StringComparison.OrdinalIgnoreCase));

            return filter?.IsChecked ?? true; // ✅ Default to true if not found
        }


        private void RefreshLogDisplay()
        {
            // Clear the AvalonEdit document
            StatusBox.Clear();

            // Reset line color mapping
            StatusColorizer.Clear(); // Add this method to your LineColorizer class

            foreach (var (level, message) in _allLogEntries)
            {
                if (ShouldDisplay(level))
                {
                    // Get current offset before appending
                    int offsetBeforeAppend = StatusBox.Document.TextLength;

                    // Append the message with newline
                    StatusBox.AppendText(message + Environment.NewLine);

                    // Get the line number of the newly added message
                    var line = StatusBox.Document.GetLineByOffset(offsetBeforeAppend);
                    int lineNumber = line.LineNumber;

                    // Apply color based on log level
                    StatusColorizer.ColorLine(lineNumber, GetBrushForLogLevel(level));
                }
            }

            // Refresh the view
            StatusBox.TextArea.TextView.Redraw();
            StatusBox.ScrollToEnd();
        }

        private readonly StringBuilder _sessionLogBuffer = new();


        private void SetLightTheme_Click(object sender, RoutedEventArgs e)
        {

            ApplyTheme("LightTheme.xaml");
            ToggleTheme(false); // Light
        }

        private void SetDarkTheme_Click(object sender, RoutedEventArgs e)
        {
           ApplyTheme("DarkTheme.xaml");
            ToggleTheme(true); // Dark
        }

        private void ApplyTheme(string themePath)
        {
            var themeDict = new ResourceDictionary { Source = new Uri(themePath, UriKind.Relative) };

            // Remove existing theme dictionary if already applied
            var existing = Application.Current.Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source != null && d.Source.OriginalString.StartsWith("Themes/"));

            if (existing != null)
                Application.Current.Resources.MergedDictionaries.Remove(existing);

            Application.Current.Resources.MergedDictionaries.Add(themeDict);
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
            OpenFileDialog dlg = new OpenFileDialog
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
                    testPlanModel.LoadedTestPlan = TestPlan.Load(file); // ✅ Load plan here
                    testPlanModel.LoadStepInfo();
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
            }
        }

        private bool _isRunning = false;

        // Fix: Add a call to the unused method in the RunTest_Click method to utilize it.  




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
                AppendMessageToStatusBox("❌ Error: No test plan loaded.", System.Windows.Media.Brushes.Red);
                return;
            }

            _isRunning = true;

            PlayToggleButton.IsChecked = true;
            PlayToggleButton.IsEnabled = false;
            StopButton.IsEnabled = true;

            ExpandAllNodes(PlanStepsTreeView);

            if (_guiListener == null)
            {
                AppendMessageToStatusBox("❌ Internal error: GuiResultListener not initialized.", System.Windows.Media.Brushes.Red);
                return;
            }

            // Create StepResultListener for step status updates
            var stepResultListener = new StepResultListener(testPlanModel);

            // Create the list of listeners (both are ResultListener)
            var resultListeners = new List<ResultListener>

{
    _tapListener,
    stepResultListener,
};

            testPlanModel.RunTestPlan(resultListeners, () =>
            {
                _isRunning = false; // ✅ Allow the Run button to work again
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

        // Update Status Box
        private void AppendMessageToStatusBox(string message, System.Windows.Media.Brush color)
        {
            // Get the current end offset before appending
            int offsetBeforeAppend = StatusBox.Document.TextLength;

            // Append text + newline
            StatusBox.AppendText(message + Environment.NewLine);

            // Get line from pre-append offset
            var line = StatusBox.Document.GetLineByOffset(offsetBeforeAppend);
            int lineNumber = line.LineNumber;

            // Apply color
            StatusColorizer.ColorLine(lineNumber, color ?? System.Windows.Media.Brushes.Black);

            // Redraw and scroll
            StatusBox.TextArea.TextView.Redraw();
            StatusBox.ScrollToEnd();
        }


        private void ExitMenu_Click(object sender, RoutedEventArgs e)
        {
            // Cleanly close the application
            Application.Current.Shutdown();
        }

        private void RecentPlan_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.Tag is string fullPath)
            {
                if (File.Exists(fullPath) && DataContext is TestPlanModel testPlanModel)
                {
                    testPlanModel.TestPlanPath = fullPath;
                    testPlanModel.LoadedTestPlan = TestPlan.Load(fullPath); // ✅ Add this
                    testPlanModel.LoadStepInfo();
                    _tapListener.RefreshStepLookup(testPlanModel.PlanSteps);

                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"Recent Test Plan Loaded: {fullPath}");
                }
                else
                {
                    MessageBox.Show("Test plan file not found.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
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
                    if (File.Exists(plan))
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

            // Optional: add disabled item if none found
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

            // Reload menu
            LoadRecentTestPlans();
        }

        private void ExpandAllNodes(ItemsControl parent)
        {
            foreach (object item in parent.Items)
            {
                if (parent.ItemContainerGenerator.ContainerFromItem(item) is TreeViewItem tvi)
                {
                    tvi.IsExpanded = true;

                    // Recursively expand child nodes
                    if (tvi.Items.Count > 0)
                    {
                        ExpandAllNodes(tvi);
                    }
                }
            }
        }


        private System.Windows.Media.Brush GetBrushForLogLevel(string level)
        {
            return level.ToUpperInvariant() switch
            {
                "PASS" => System.Windows.Media.Brushes.MediumSeaGreen,
                "FAIL" => System.Windows.Media.Brushes.OrangeRed,
                "ABORT" => System.Windows.Media.Brushes.Gold,
                "ERROR" => System.Windows.Media.Brushes.Red,
                "WARNING" => System.Windows.Media.Brushes.Orange,
                "DEBUG" => System.Windows.Media.Brushes.DarkGray,
                "INFO" => System.Windows.Media.Brushes.CornflowerBlue,
                _ => System.Windows.Media.Brushes.DarkKhaki
            };
        }


    }



class LineColorizer : DocumentColorizingTransformer
    {
        private readonly Dictionary<int, System.Windows.Media.Brush> _lineColors = new();

        public void ColorLine(int lineNumber, System.Windows.Media.Brush color)
        {
            _lineColors[lineNumber] = color;
        }

        public void Clear()
        {
            _lineColors.Clear();
        }

        protected override void ColorizeLine(DocumentLine line)
        {
            if (_lineColors.TryGetValue(line.LineNumber, out System.Windows.Media.Brush color))
            {
                ChangeLinePart(line.Offset, line.EndOffset, element =>
                {
                    element.TextRunProperties.SetForegroundBrush(color);
                });
            }
        }
    }
}