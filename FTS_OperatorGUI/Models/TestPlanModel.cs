using FTS_OperatorGUI.Services;
using OpenTap;
using OpenTap.Diagnostic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;



namespace FTS_OperatorGUI.Models
{
    public class TestPlanModel : INotifyPropertyChanged
    {
        public static TestPlanModel? Instance { get; private set; }
        public ObservableCollection<StepInfo> PlanSteps { get; } = new();
        public ObservableCollection<StepInfo> FlatSteps { get; } = new();
        public BulkObservableCollection<StatusMessage> AllMessages { get; set; } = new();
        public BulkObservableCollection<StatusMessage> FilteredMessages { get; } = new();
        public List<(string Key, string Value)> MetaMessages { get; } = new();
        public bool IsTapSettingsLoaded { get; set; } = false;

        private ResultListener? _csvResultListener;


        public ObservableCollection<StatusFilter> StatusFilters { get; } = new()
        {
            new StatusFilter { Emoji = "🟢", Label = "Pass", Count = 0, IsChecked = true },
            new StatusFilter { Emoji = "❌", Label = "Fail", Count = 0, IsChecked = true },
            new StatusFilter { Emoji = "🐞", Label = "Debug", Count = 0, IsChecked = false },
            new StatusFilter { Emoji = "ℹ️", Label = "Info", Count = 0, IsChecked = false },
            new StatusFilter { Emoji = "⚠️", Label = "Warning", Count = 0, IsChecked = true },
            new StatusFilter { Emoji = "🚩", Label = "Error", Count = 0, IsChecked = true }
        };




        private DispatcherTimer? _timer;
        private DateTime _testStartTime;
        private CancellationTokenSource? source;
        private Verdict? _lastTestVerdict = null;
        public string? LastSerialNumber { get; set; } = null;

        public Action<DateTime, LogLevel, string, string>? MessageBus { get; set; }

        // Plugin discovery is expensive: run it once, in the background, as early as possible.
        // BelowNormal priority so instrument I/O threads (SCPI) win the CPU during startup.
        // Called from App.OnStartup.
        private static readonly Lazy<Task> _pluginSearch = new(() =>
        {
            var tcs = new TaskCompletionSource();
            new Thread(() =>
            {
                try { PluginManager.Search(); tcs.SetResult(); }
                catch (Exception ex) { tcs.SetException(ex); }
            })
            { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
            return tcs.Task;
        });
        public static Task EnsurePluginsSearched() => _pluginSearch.Value;

        private string _testTime = "00:00:000";
        public string TestTime
        {
            get => _testTime;
            set { _testTime = value; RaisePropertyChanged(nameof(TestTime)); }
        }

        private string _statusText = string.Empty;
        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; RaisePropertyChanged(nameof(StatusText)); }
        }

        private string? _testPlanPath;

        public string? TestPlanPath
        {
            get => _testPlanPath;
            set
            {
                if (_testPlanPath == value)
                    return;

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






        private string? _testSettingsPath;

        public string? TestSettingsPath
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

        private string? _serialNumber = "";
        public string? SerialNumber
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

                if (_testPlanRunning)
                {
                    ResetTimer();     // force time to 0 immediately
                    StartTimer();
                }
                else
                {
                    StopTimer();
                }
            }
        }


        private string _settingUsedPath = string.Empty;
        public string SettingUsedPath
        {
            get => _settingUsedPath;
            set { _settingUsedPath = value; RaisePropertyChanged(nameof(SettingUsedPath)); }
        }



        private TestPlan? _loadedTestPlan;
        public TestPlan? LoadedTestPlan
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


        public DutSettings? Dut { get; private set; }
        public ConnectionSettings? Connections { get; private set; }
        public InstrumentSettings? Instruments { get; private set; }



        public void LoadTapSettings(string path)
        {
            var loader = new FTS_OperatorGUI.Services.LoadSetting();
            loader.LoadFromTapSettings(path);
            TestSettingsPath = loader.TestSettingsPath!;

            Dut = loader.Dut!;
            Connections = loader.Connections!;
            Instruments = loader.Instruments!;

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
            // Single Reset notification instead of one UI update per message
            var active = StatusFilters.Where(f => f.IsChecked).Select(f => f.Label).ToHashSet();
            FilteredMessages.ReplaceAll(AllMessages.Where(m => active.Contains(m.Type.ToString())));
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
                if (_timer == null)
                {
                    _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                    _timer.Tick += Timer_Tick;   // subscribe once only
                }
                _timer.Start();
            });
        }
        public void ResetTimer()
        {
            _testStartTime = DateTime.Now;

            // Force immediate UI update
            RaisePropertyChanged(nameof(TestTime));
        }




        private void StopTimer() => _timer?.Stop();

        private void Timer_Tick(object? sender, EventArgs e)
        {
            var elapsed = DateTime.Now - _testStartTime;
            TestTime = elapsed.ToString(@"mm\:ss\:fff");
        }


        public void RunTestPlan(IEnumerable<ResultListener> customListeners, Action? onComplete = null)
        {
            Task.Run(async () =>
            {
                // ------------------------------
                // 1️⃣ Attach GUI log listeners early
                // ------------------------------
                foreach (var listener in customListeners)
                {
                    if (listener is ILogListener logListener)
                        OpenTap.Log.AddListener(logListener);
                }

                // ------------------------------
                // 2️⃣ Plugin discovery (done once, shared with startup)
                // ------------------------------
                try
                {
                    await EnsurePluginsSearched().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _ = Application.Current.Dispatcher.BeginInvoke(() =>
                    {
                        StatusText = $"Plugin discovery failed: {ex.Message}";
                        TestPlanRunning = false;
                    });
                    return;
                }

                // ------------------------------
                // 3️⃣ Load TestPlan
                // ------------------------------
                TestPlan testPlan;
                try
                {
                    testPlan = TestPlan.Load(TestPlanPath);
                }
                catch (TestPlan.PlanLoadException ex)
                {
                    _ = Application.Current.Dispatcher.BeginInvoke(() =>
                    {
                        StatusText = $"Failed to load test plan: {ex.Message}";
                        TestPlanRunning = false;
                    });
                    return;
                }

                // ------------------------------
                // 4️⃣ Prepare UI (synchronous: the run must not start before the UI is reset)
                // ------------------------------
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (Application.Current.MainWindow is MainWindow mw &&
                        mw.DataContext is TestPlanModel model)
                    {
                        if (!string.IsNullOrWhiteSpace(model.SerialNumber) && model.SerialNumber != LastSerialNumber)
                        {
                            // Clear old log messages
                            model.AllMessages.Clear();
                            model.FilteredMessages.Clear();

                            // Reset filter counts
                            foreach (var filter in model.StatusFilters)
                                filter.Count = 0;

                            // Remember the SerialNumber for next test
                            LastSerialNumber = model.SerialNumber;
                        }

                        // Always reset step statuses for fresh run
                        ResetStepStatuses(model.FlatSteps);

                        // Always clear the StatusBox display
                        mw.StatusBox.Clear();
                        mw.StatusBox.ScrollToHome();
                    }

                    // Reset overall test state
                    PlanVerdict = Verdict.Inconclusive;
                    TestPlanRunning = true;
                    _testStartTime = DateTime.Now;
                });


                // ------------------------------
                // 5️⃣ Build ResultListener list
                // ------------------------------
                var allListeners = new List<ResultListener> { new LogResultListener() };
                allListeners.AddRange(customListeners);

                // Optional CSV listener
                var csvType = ResultListenerHelper.GetCsvResultListenerType();
                if (csvType != null && !allListeners.Any(l => l.GetType() == csvType))
                {
                    _csvResultListener = (ResultListener)Activator.CreateInstance(csvType)!;
                    allListeners.Add(_csvResultListener);
                }

                // ------------------------------
                // 6️⃣ Metadata
                // ------------------------------
                var metaData = new List<ResultParameter>
                {
                    new ResultParameter("", "SerialNumber", SerialNumber, "SerialNumber")
                };


                source = new CancellationTokenSource();

                try
                {
                    // ------------------------------
                    // 7️⃣ Execute TestPlan inside a Session
                    // ------------------------------
                    using (Session.Create(SessionOptions.OverlayComponentSettings))
                    {
                        var run = await testPlan.ExecuteAsync(
                            allListeners,  // ResultListeners
                            metaData,      // ResultParameters
                            null,          // parent
                            source.Token   // CancellationToken
                        ).ConfigureAwait(false);

                        // Async: the test thread must not wait for the UI thread
                        _ = Application.Current.Dispatcher.BeginInvoke(() =>
                        {
                            PlanVerdict = run.Verdict;
                            _lastTestVerdict = run.Verdict;
                        });
                    } // Session disposed here → logs fully written
                }
                catch (Exception ex)
                {
                    _ = Application.Current.Dispatcher.BeginInvoke(() =>
                    {
                        StatusText = $"Test execution error: {ex.Message}";
                    });
                }
                finally
                {
                    // ------------------------------
                    // 8️⃣ UI completion
                    // ------------------------------
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        TestPlanRunning = false;
                        onComplete?.Invoke();

                        var duration = DateTime.Now - _testStartTime;
                        string summaryMessage = $"Test completed for SN {SerialNumber} in {duration.TotalSeconds:F3}s. Status: {PlanVerdict}";

                        if (Application.Current.MainWindow is MainWindow mw && mw.GuiLogListener != null)
                        {
                            // Use "Summary" as the log level
                            mw.GuiLogListener.ReportLog(summaryMessage, "Summary");
                        }

                        // Notify subscribers
                        OnTestCompleted(PlanVerdict);
                    });


                    // ------------------------------
                    // 9️⃣ Cleanup GUI log listeners (safe after session)
                    // ------------------------------
                    OpenTap.Log.Flush();

                    foreach (var listener in customListeners)
                    {
                        if (listener is ILogListener logListener)
                            OpenTap.Log.RemoveListener(logListener);
                    }
                }
            });
        }

        // Recursive reset for all StepInfo objects
        public static void ResetStepStatuses(IEnumerable<StepInfo> steps)
        {
            foreach (var step in steps)
            {
                step.TestState = null; // Reset status -> triggers IconSymbol update

                // If the step has children, reset them too
                if (step.Children != null && step.Children.Any())
                {
                    ResetStepStatuses(step.Children);
                }
            }
        }




        public void ResetStatusFilterCounters()
        {
            foreach (var filter in StatusFilters)
            {
                filter.Count = 0;
            }
        }


        public void AbortTestPlan() => source?.Cancel();

        public void OnTestCompleted(Verdict result)
        {
            if (Application.Current.MainWindow is not MainWindow mw ||
                mw.DataContext is not TestPlanModel model)
                return;

            // Get log path separately (CSV will be renamed by FinalizeAndDistributeCsv)
            var (_, logPath) = ResultListenerHelper.GetFinalResultPaths("TestResults");

            // --- Rename + move to LocalFolder + copy to NetworkFolder ---
            string finalCsvPath = "";
            try
            {
                finalCsvPath = ResultListenerHelper.FinalizeAndDistributeCsv("TestResults");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"CSV finalize failed: {ex.Message}");
                Application.Current.Dispatcher.Invoke(() =>
                    mw.GuiLogListener?.ReportLog($"⚠ CSV finalize failed: {ex.Message}", "Warning"));
            }

            // --- Update GUI log ---
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (mw.GuiLogListener != null)
                {
                    if (!string.IsNullOrEmpty(finalCsvPath))
                        mw.GuiLogListener.ReportLog($"CSV: {finalCsvPath}", "Summary");
                    if (!string.IsNullOrEmpty(logPath))
                        mw.GuiLogListener.ReportLog($"Log: {logPath}", "Summary");
                }
            });

#if DEBUG
            Debug.WriteLine($"CSV: {finalCsvPath}");
            Debug.WriteLine($"Log: {logPath}");
#endif

            // --- Clear serial number on pass ---
            if (result == Verdict.Pass && !string.IsNullOrWhiteSpace(model.SerialNumber))
            {
                LastSerialNumber = null;
                model.SerialNumber = string.Empty;
            }

            // --- Clear META for next run ---
            TestPlanModel.Instance?.MetaMessages.Clear();
        }

        // Fills PlanSteps from an already loaded plan (no second TestPlan.Load)
        public void LoadStepInfo(TestPlan plan)
        {
            PlanSteps.Clear();
            int stepCounter = 1;
            foreach (var step in plan.Steps)
                PlanSteps.Add(CreateStepInfoRecursive(step, ref stepCounter));
        }

        private static StepInfo CreateStepInfoRecursive(ITestStep step, ref int stepCounter)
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

        // Only the last lines are loaded: a full session log can be very large.
        public void LoadPreviousLogMessages(int maxLines = 500)
        {
            string logFilePath = SessionLogs.GetSessionLogFilePath();

            if (!File.Exists(logFilePath)) return;

            var messages = File.ReadLines(logFilePath)
                .TakeLast(maxLines)
                .Select(line => new StatusMessage(line,
                    line.Contains("Error") ? MessageType.Error :
                    line.Contains("Warning") ? MessageType.Warning :
                    line.Contains("Debug") ? MessageType.Debug :
                    MessageType.Info))
                .ToList();

            AllMessages.AddRange(messages);
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        public void RaisePropertyChanged(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}