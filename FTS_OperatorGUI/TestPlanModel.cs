using FTS_OperatorGUI;
using FTS_OperatorGUI.Services;
using OpenTap;
using OpenTap.Diagnostic;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Quic;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using static System.Collections.Specialized.BitVector32;

namespace FTS_OperatorGUI
{
    public class TestPlanModel : INotifyPropertyChanged
    {
        public static TestPlanModel Instance { get; private set; }
        public ObservableCollection<StepInfo> PlanSteps { get; } = new();
        public ObservableCollection<StepInfo> FlatSteps { get; } = new();
        public ObservableCollection<StatusMessage> AllMessages { get; set; } = new();
        public ObservableCollection<StatusMessage> FilteredMessages { get; } = new();
        public bool IsTapSettingsLoaded { get; set; } = false;

        public ObservableCollection<StatusFilter> StatusFilters { get; } = new()
        {
            new StatusFilter { Emoji = "🟢", Label = "Pass", Count = 0, IsChecked = true },
            new StatusFilter { Emoji = "❌", Label = "Fail", Count = 0, IsChecked = true },
            new StatusFilter { Emoji = "🐞", Label = "Debug", Count = 0, IsChecked = false },
            new StatusFilter { Emoji = "ℹ️", Label = "Info", Count = 0, IsChecked = false },
            new StatusFilter { Emoji = "⚠️", Label = "Warning", Count = 0, IsChecked = true },
            new StatusFilter { Emoji = "🚩", Label = "Error", Count = 0, IsChecked = true }
        };


        private DispatcherTimer _timer;
        private DateTime _testStartTime;
        private CancellationTokenSource source;
        private Verdict? _lastTestVerdict = null;
        public string LastSerialNumber { get; set; } = null;

        public Action<string, Brush> MessageBus { get; set; }

        private string _testTime = "00:00:000";
        public string TestTime
        {
            get => _testTime;
            set { _testTime = value; RaisePropertyChanged(nameof(TestTime)); }
        }

        private string _statusText;
        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; RaisePropertyChanged(nameof(StatusText)); }
        }

        private string _testPlanPath = "";
        public string TestPlanPath
        {
            get => _testPlanPath;
            set
            {
                _testPlanPath = value;
                RaisePropertyChanged(nameof(TestPlanPath));
                RaisePropertyChanged(nameof(TestPlanDisplayName));
                RaisePropertyChanged(nameof(IsPlanLoaded));
            }
        }


        public string DutSummary =>
        Dut != null
            ? (Dut.GetDefault<IDut>()?.ToString() ?? "Not Available")
            : "Not Loaded";
        public string InstrumentsSummary =>
            Instruments != null && Instruments.Any()
                ? string.Join(", ", Instruments.Select(i => i.Name))
                : "None";

        public string ConnectionsSummary =>
            Connections != null
                ? Connections.Count.ToString()
                : "None";






        private string _testSettingsPath = "";
        public string TestSettingsPath
        {
            get => _testSettingsPath;
            set
            {
                _testSettingsPath = value;
                RaisePropertyChanged(nameof(TestSettingsPath));
                RaisePropertyChanged(nameof(TestSettingsDisplayName));
            }
        }

        public string TestPlanDisplayName => string.IsNullOrEmpty(TestPlanPath) ? string.Empty : Path.GetFileName(TestPlanPath);

        public string TestSettingsDisplayName => string.IsNullOrEmpty(TestSettingsPath) ? string.Empty : Path.GetFileName(TestSettingsPath);

        public bool IsPlanLoaded => !string.IsNullOrEmpty(TestPlanPath);

        private string _serialNumber = "";
        public string SerialNumber
        {
            get => _serialNumber;
            set
            {
                if (_serialNumber != value)
                {
                    _serialNumber = value?.Trim();
                    RaisePropertyChanged(nameof(SerialNumber));
                }
            }
        }

        private Verdict _planVerdict;
        public Verdict PlanVerdict
        {
            get => _planVerdict;
            set { _planVerdict = value; RaisePropertyChanged(nameof(PlanVerdict)); }
        }




        private bool _testPlanRunning;
        public bool TestPlanRunning
        {
            get => _testPlanRunning;
            set
            {
                _testPlanRunning = value;
                RaisePropertyChanged(nameof(TestPlanRunning));
                if (_testPlanRunning) StartTimer();
                else StopTimer();
            }
        }

        private string _settingUsedPath;
        public string SettingUsedPath
        {
            get => _settingUsedPath;
            set { _settingUsedPath = value; RaisePropertyChanged(nameof(SettingUsedPath)); }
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


        public DutSettings Dut { get; private set; }
        public ConnectionSettings Connections { get; private set; }
        public InstrumentSettings Instruments { get; private set; }


        public void LoadTapSettings(string path)
        {
            var loader = new FTS_OperatorGUI.Services.LoadSetting();
            loader.LoadFromTapSettings(path);
            TestSettingsPath = loader.TestSettingsPath;

            Dut = loader.Dut;
            Connections = loader.Connections;
            Instruments = loader.Instruments;

            RaisePropertyChanged(nameof(Dut));
            RaisePropertyChanged(nameof(Connections));
            RaisePropertyChanged(nameof(Instruments));
            RaisePropertyChanged(nameof(DutSummary));
            RaisePropertyChanged(nameof(ConnectionsSummary));
            RaisePropertyChanged(nameof(InstrumentsSummary));

        }




        public ObservableCollection<string> AvailableSettings { get; set; } = new();

        public TestPlanModel()
        {
            Instance = this;
            PlanVerdict = Verdict.Inconclusive;
        }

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


        public void UpdateFilteredMessages()
        {
            var filtered = AllMessages.Where(m => StatusFilters.Any(f => f.Label == m.Type.ToString() && f.IsChecked)).ToList();
            FilteredMessages.Clear();
            foreach (var msg in filtered)
                FilteredMessages.Add(msg);
        }

      


        public void AppendStatusMessage(string message, MessageType type = MessageType.Info)
        {
            var msg = new StatusMessage(message, type);
            AllMessages.Add(msg);
        }



        private void StartTimer()
        {
            _testStartTime = DateTime.Now;
            Application.Current.Dispatcher.Invoke(() =>
            {
                _timer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                _timer.Tick += Timer_Tick;
                _timer.Start();
            });
        }

        private void StopTimer() => _timer?.Stop();

        private void Timer_Tick(object sender, EventArgs e)
        {
            var elapsed = DateTime.Now - _testStartTime;
            TestTime = elapsed.ToString(@"mm\:ss\:fff");
        }

        public void RunTestPlan(IEnumerable<ResultListener> listeners, Action onComplete = null)
        {
            Task.Run(async () =>
            {
                SessionLogs.Initialize("SessionLogs/OperatorGUI.txt");
                var tapTrace = OpenTap.Log.CreateSource("TestResult");
                tapTrace.TraceEvent(LogEventType.Information, 0, "OpenTAP TraceSource is working!");

                try { await PluginManager.SearchAsync().ConfigureAwait(false); }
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
                try { testPlan = TestPlan.Load(TestPlanPath); }
                catch (TestPlan.PlanLoadException ex)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        StatusText = $"Failed to load test plan: {ex.Message}";
                        TestPlanRunning = false;
                    });
                    return;
                }

                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (_lastTestVerdict == Verdict.Pass)
                    {
                        if (Application.Current.MainWindow is MainWindow mw &&
                            mw.DataContext is TestPlanModel model)
                        {
                            model.AllMessages.Clear();
                            model.FilteredMessages.Clear();
                            foreach (var filter in model.StatusFilters)
                                filter.Count = 0;

                            // Clear StatusBox text
                            mw.StatusBox.Text = string.Empty;
                            mw.StatusBox.ScrollToHome();
                        }
                    }
                    PlanVerdict = Verdict.Inconclusive;
                    TestPlanRunning = true;
                });

                source = new CancellationTokenSource();
                foreach (var listener in listeners)
                    if (listener is ILogListener logListener)
                        OpenTap.Log.AddListener(logListener);

                var metaData = new List<ResultParameter>
                {
                    new ResultParameter("", "SN", SerialNumber, new MetaDataAttribute(false, "SN"))
                };
                try
                {
                    var run = await testPlan.ExecuteAsync(listeners, metaData, null, source.Token).ConfigureAwait(false);

                    // Update PlanVerdict on UI thread
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        PlanVerdict = run.Verdict;
                        // Save last verdict to decide if StatusBos is cleared or not
                        _lastTestVerdict = run.Verdict;

                        // ✅ Call OnTestCompleted here with the final verdict
                        OnTestCompleted(run.Verdict);
                    });
                }
                catch (Exception ex)
                {
                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"Test plan execution failed: {ex.Message}");
                    Application.Current.Dispatcher.Invoke(() => StatusText = "Test plan execution error.");
                }
                finally
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        TestPlanRunning = false;
                        onComplete?.Invoke();
                        var duration = DateTime.Now - _testStartTime;
                        var summary = $"Test completed in {duration.TotalSeconds:F3}s. Status: {PlanVerdict.ToString().ToUpper()}";
                        var brush = PlanVerdict switch
                        {
                            Verdict.Pass => Brushes.Green,
                            Verdict.Fail => Brushes.Red,
                            Verdict.Aborted => Brushes.Orange,
                            Verdict.Error => Brushes.Magenta,
                            _ => Brushes.Black
                        };
                        MessageBus?.Invoke(summary, brush);
                    });

                    foreach (var listener in listeners)
                        if (listener is ILogListener logListener)
                            OpenTap.Log.RemoveListener(logListener);
                }
            });
        }


        public void AbortTestPlan() => source?.Cancel();

        public void OnTestCompleted(Verdict result)
        {
            if (Application.Current.MainWindow is MainWindow mw &&
                mw.DataContext is TestPlanModel model)
            {
                if (result == Verdict.Pass)
                {
                    Debug.WriteLine("Test passed → clearing serial number.");
                    LastSerialNumber = null;
                    model.SerialNumber = string.Empty; // update binding
                }
                else if (result == Verdict.Fail)
                {
                    Debug.WriteLine($"Test failed → retaining serial number: {LastSerialNumber}");
                    // Keep LastSerialNumber for re-test
                }
            }
        }




        public void LoadStepInfo()
        {
            PlanSteps.Clear();
            if (!File.Exists(TestPlanPath)) return;

            try
            {
                var plan = TestPlan.Load(TestPlanPath);
                int stepCounter = 1;
                foreach (var step in plan.Steps)
                {
                    var stepInfo = CreateStepInfoRecursive(step, ref stepCounter);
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
                StepNumber = stepCounter++
            };

            var childrenProp = step.GetType().GetProperty("ChildTestStep") ?? step.GetType().GetProperty("ChildTestSteps");
            if (childrenProp?.GetValue(step) is IEnumerable<ITestStep> children)
            {
                foreach (var child in children)
                    stepInfo.Children.Add(CreateStepInfoRecursive(child, ref stepCounter));
            }

            return stepInfo;
        }

        public void LoadPreviousLogMessages()
        {
            string logFilePath = Path.Combine(SessionLogs.GetSessionLogFilePath(), "OperatorGUI.txt");
            if (!File.Exists(logFilePath)) return;

            var lines = File.ReadAllLines(logFilePath);
            foreach (var line in lines)
            {
                var type = MessageType.Info;
                if (line.Contains("Error")) type = MessageType.Error;
                else if (line.Contains("Warning")) type = MessageType.Warning;
                else if (line.Contains("Debug")) type = MessageType.Debug;
                AppendStatusMessage(line, type);
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        public void RaisePropertyChanged(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
