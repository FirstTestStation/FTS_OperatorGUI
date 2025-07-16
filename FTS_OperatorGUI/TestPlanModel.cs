using FTS_OperatorGUI;
using OpenTap;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Timers;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Globalization;
using System.Windows.Data;
using System.Net.Quic;
using OpenTap.Diagnostic;
using static System.Collections.Specialized.BitVector32;


namespace FTS_OperatorGUI
{
    public static class AppSettings
    {
        public static bool EnableDebugLog { get; set; } = false;
    }

    public enum MessageType
    {
        Info,
        Debug,
        Warning,
        Error,
        Pass,
        Fail
    }

    public class StatusMessage
    {
        public string Text { get; set; }
        public MessageType Type { get; set; }
        public Brush Color { get; set; }

        public StatusMessage(string text, MessageType type)
        {
            Text = text;
            Type = type;
            Color = type switch
            {
                MessageType.Info => Brushes.CornflowerBlue,
                MessageType.Debug => Brushes.Gray,
                MessageType.Warning => Brushes.Orange,
                MessageType.Error => Brushes.Red,
                _ => Brushes.Black
            };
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

 
    public class TestPlanModel : INotifyPropertyChanged
    {

        public ObservableCollection<StepInfo> PlanSteps { get; } = new ObservableCollection<StepInfo>();
        public ObservableCollection<StatusMessage> AllMessages { get; set; } = new();
        public ObservableCollection<StatusMessage> FilteredMessages { get; } = new();


        private DispatcherTimer _timer;           // <-- Needed
        private DateTime _testStartTime;          // <-- Needed
        public Action<string, Brush> MessageBus { get; set; }


        private string _testTime = "00:00:000";

        public ObservableCollection<StatusFilter> StatusFilters { get; }
      = new ObservableCollection<StatusFilter>
  {
        new StatusFilter { Emoji = "✅", Label = "Pass", Count = 0, IsChecked = true },
        new StatusFilter { Emoji = "❌", Label = "Fail", Count = 0, IsChecked = true },
        new StatusFilter { Emoji = "🐞", Label = "Debug", Count = 0, IsChecked = false },
        new StatusFilter { Emoji = "ℹ️", Label = "Info", Count = 0, IsChecked = false },
        new StatusFilter { Emoji = "⚠️", Label = "Warning", Count = 0, IsChecked = true },
        new StatusFilter { Emoji = "🛑", Label = "Error", Count = 0, IsChecked = true }

  };


        private string statusText;
        public string StatusText
        {
            get => statusText;
            set
            {
                statusText = value;
                RaisePropertyChanged(nameof(StatusText));

            }
        }

        // Add this property:
        public bool IsPlanLoaded
        {
            get
            {
                return !string.IsNullOrEmpty(TestPlanPath);
            }
        }
        public void UpdateFilteredMessages()
        {
            var filtered = AllMessages
                .Where(m => StatusFilters.Any(f => f.Label == m.Type.ToString() && f.IsChecked))
                .ToList();

            FilteredMessages.Clear();
            foreach (var msg in filtered)
                FilteredMessages.Add(msg);
        }

        private TestPlan _loadedTestPlan;
        public TestPlan LoadedTestPlan
        {
            get => _loadedTestPlan;
            set
            {
                if (_loadedTestPlan != value)
                {
                    _loadedTestPlan = value;
                    RaisePropertyChanged(nameof(LoadedTestPlan));
                    RaisePropertyChanged(nameof(IsPlanLoaded));
                }
            }
        }



        // Call UpdateFilteredMessages when filters change
        public void Initialize()
        {
            foreach (var filter in StatusFilters)
            {
                filter.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(StatusFilter.IsChecked))
                        UpdateFilteredMessages();
                };
            }
        }

        public void AppendStatusMessage(string message, MessageType type = MessageType.Info)
        {
            var msg = new StatusMessage(message, type);
            AllMessages.Add(msg);
        }



        public string TestPlanDisplayName =>
        string.IsNullOrEmpty(TestPlanPath) ? string.Empty : Path.GetFileName(TestPlanPath);

        private string _testPlanPath = ""; // Initialize with an empty string to avoid null reference issues
        public string TestPlanPath
        {

            get => _testPlanPath;
            set
            {
                _testPlanPath = value;
                RaisePropertyChanged(nameof(TestPlanPath));
                RaisePropertyChanged(nameof(TestPlanDisplayName));
            }
        }

        private string _serialNumber = "";
        public string SerialNumber
        {
            get => _serialNumber;
            set
            {
                _serialNumber = value;
                RaisePropertyChanged(nameof(SerialNumber));
            }
        }

        private Verdict planVerdict;
        public Verdict PlanVerdict
        {
            get => planVerdict;
            set
            {
                planVerdict = value;
                RaisePropertyChanged(nameof(PlanVerdict));
            }
        }


        private bool _testPlanRunning = false;

        public bool TestPlanRunning
        {
            get => _testPlanRunning;
            set
            {
                if (_testPlanRunning != value)
                {
                    _testPlanRunning = value;
                    RaisePropertyChanged(nameof(TestPlanRunning));
                    if (_testPlanRunning)
                        StartTimer();
                    else
                        StopTimer();
                }
            }
        }

        public string TestTime
        {
            get => _testTime;
            set
            {
                if (_testTime != value)
                {
                    _testTime = value;
                    RaisePropertyChanged(nameof(TestTime));
                }
            }
        }

        private void StartTimer()
        {
            _testStartTime = DateTime.Now;

            Application.Current.Dispatcher.Invoke(() =>
            {
                if (_timer == null)
                {
                    _timer = new DispatcherTimer();
                    _timer.Interval = TimeSpan.FromSeconds(1);
                    _timer.Tick += Timer_Tick;
                }
                _timer.Start();
            });
        }


        private void StopTimer()
        {
            _timer?.Stop();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            var elapsed = DateTime.Now - _testStartTime;
            TestTime = elapsed.ToString(@"mm\:ss\:fff");


        }

        private CancellationTokenSource source;



        public void RunTestPlan(IEnumerable<ResultListener> listeners, Action onComplete = null)
        {
            Task.Run(async () =>
            {
   

                SessionLogs.Initialize("SessionLogs/OperatorGUI.txt");
                OpenTap.TraceSource tapTrace = OpenTap.Log.CreateSource("TestResult");
                tapTrace.TraceEvent(LogEventType.Information, 0, "OpenTAP TraceSource is working!");


                try
                {
                    await PluginManager.SearchAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"Plugin search failed: {ex.Message}");
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        StatusText = "Plugin discovery failed.";
                        TestPlanRunning = false;
                    });
                    return;
                }

                TestPlan testPlan;
                try
                {
                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"TestPlanPath: {TestPlanPath}");
                    testPlan = TestPlan.Load(TestPlanPath);
                }
                catch (OpenTap.TestPlan.PlanLoadException ex)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        StatusText = $"Failed to load test plan: {ex.Message}";
                        TestPlanRunning = false;
                    });
                    if (AppSettings.EnableDebugLog)
                        if (AppSettings.EnableDebugLog)
                            Debug.WriteLine(ex.ToString());
                    return;
                }

                Application.Current.Dispatcher.Invoke(() =>
                {
                    PlanVerdict = Verdict.Inconclusive;
                    TestPlanRunning = true;
                });

                source = new CancellationTokenSource();

                foreach (var listener in listeners)
                {
                    if (listener is ILogListener logListener)
                        OpenTap.Log.AddListener(logListener);
                }

                var metaData = new List<ResultParameter>
        {
            new ResultParameter("", "SN", SerialNumber, new MetaDataAttribute(false, "SN"))
        };

                try
                {
                    TestPlanRun run = await testPlan.ExecuteAsync(listeners, metaData, null, source.Token)
                                                    .ConfigureAwait(false);

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        PlanVerdict = run.Verdict;
                    });
                }
                catch (Exception ex)
                {
                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"Test plan execution failed: {ex.Message}");
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        StatusText = "Test plan execution error.";
                    });
                }
                finally
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        TestPlanRunning = false;
                        onComplete?.Invoke(); // ✅ Notify the UI that we're done

                        TimeSpan duration = DateTime.Now - _testStartTime; // <-- This is total time
                        string verdictText = PlanVerdict.ToString().ToUpper();
                        string summary = $"✅ Test completed in {duration.TotalSeconds:F3} seconds. Status is {verdictText}.";
                        // ✅ Set color based on verdict
                        Brush verdictBrush = verdictText switch
                        {
                            "PASS" => Brushes.Green,
                            "FAIL" => Brushes.Red,
                            "ABORTED" => Brushes.Orange,
                            _ => Brushes.Black
                        };

                        // ✅ Send message + color to MainWindow
                        MessageBus?.Invoke(summary, verdictBrush);
                    });

                    // ✅ Cleanup: Remove log listeners
                    foreach (var listener in listeners)
                    {
                        if (listener is ILogListener logListener)
                            OpenTap.Log.RemoveListener(logListener);
                    }
                }
            });
        }



        public void AbortTestPlan()
        {
            source?.Cancel();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public void RaisePropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public void LoadStepInfo()
        {
            PlanSteps.Clear();

            if (!File.Exists(TestPlanPath))
                return;

            try
            {
                var plan = TestPlan.Load(TestPlanPath);
                int stepCounter = 1;  // Declare here

                foreach (var step in plan.Steps)
                {
                    var stepInfo = CreateStepInfoRecursive(step, ref stepCounter);  // Pass by ref
                    PlanSteps.Add(stepInfo);
                }
            }
            catch (Exception ex)
            {
                if (AppSettings.EnableDebugLog)
                    Debug.WriteLine($"Failed to load steps: {ex.Message}");
            }
        }

        private StepInfo CreateStepInfoRecursive(ITestStep step, ref int stepCounter)
        {
            var stepInfo = new StepInfo
            {
                Name = step.Name,
                StepType = step.GetType().Name,
                StepNumber = stepCounter++   // Increment stepCounter here
            };

            var childrenProp = step.GetType().GetProperty("ChildTestStep") ?? step.GetType().GetProperty("ChildTestSteps");
            if (childrenProp != null)
            {
                var children = childrenProp.GetValue(step) as IEnumerable<ITestStep>;
                if (children != null)
                {
                    foreach (var child in children)
                    {
                        stepInfo.Children.Add(CreateStepInfoRecursive(child, ref stepCounter));  // Pass ref again
                    }
                }
            }

            return stepInfo;
        }


        public void LoadPreviousLogMessages()
        {
            // Replace the problematic line with the following code:  
            string logFilePath = Path.Combine(SessionLogs.GetSessionLogFilePath(), "OperatorGUI.txt");

            if (File.Exists(logFilePath))
            {
                var lines = File.ReadAllLines(logFilePath);
                foreach (var line in lines)
                {
                    // Filter or classify log level (optional)
                    var type = MessageType.Info;
                    if (line.Contains("Error")) type = MessageType.Error;
                    else if (line.Contains("Warning")) type = MessageType.Warning;
                    else if (line.Contains("Debug")) type = MessageType.Debug;

                    AppendStatusMessage(line, type); // Adds to AllMessages and refreshes the StatusBox
                }
            }
        }






    }
}
