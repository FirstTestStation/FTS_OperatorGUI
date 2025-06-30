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


namespace FTS_OperatorGUI
{

    public class StepInfo : INotifyPropertyChanged
    {
        private bool? passed = null;  // nullable bool: null = not run, true = pass, false = fail
        public bool? Passed
        {
            get => passed;
            set
            {
                if (passed != value)
                {
                    passed = value;
                    RaisePropertyChanged(nameof(Passed));
                    RaisePropertyChanged(nameof(IconSymbol));
                    RaisePropertyChanged(nameof(IconColor));
                }
            }
        }

    

        public string IconSymbol
        {
            get
            {
                if (Passed == null) return "☐";   // empty square box for not run
                return Passed.Value ? "✔" : "✘";  // checkmark or cross
            }
        }

        public Brush IconColor
        {
            get
            {
                if (Passed == null) return Brushes.Gray;      // gray for not run
                return Passed.Value ? Brushes.Green : Brushes.Red;
            }
        }

        public int StepNumber { get; set; }
        public string Name { get; set; }
        public string StepType { get; set; }
        public ObservableCollection<StepInfo> Children { get; set; } = new ObservableCollection<StepInfo>();


        public event PropertyChangedEventHandler PropertyChanged;
        private void RaisePropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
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
        private DispatcherTimer _timer;           // <-- Needed
        private DateTime _testStartTime;          // <-- Needed

        private string _testTime = "00:00:000";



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

        public event Action<string, Brush> OnStatusMessage;

        public void AppendStatusMessage(string message, Brush color = null)
        {
            OnStatusMessage?.Invoke(message, color);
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

        public void RunTestPlan()
        {
            Task.Run(async () =>
            {
                SessionLogs.Initialize("OperatorGUI.txt");

                try
                {
                    await PluginManager.SearchAsync();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Plugin search failed: {ex.Message}");
                    throw new InvalidOperationException("Simulated plugin discovery failure", ex);
                }

                TestPlan testPlan = null;
                try
                {
                    Debug.WriteLine($"TestPlanPath: {TestPlanPath}");
                    testPlan = TestPlan.Load(TestPlanPath);
                }
                catch (OpenTap.TestPlan.PlanLoadException ex)
                {
                    StatusText = $"Failed to load test plan: {ex.Message}";
                    Debug.WriteLine(ex.ToString());
                    return;
                }

                PlanVerdict = Verdict.Inconclusive;

                // Create the listener with the current steps
                var stepResultListener = new StepResultListener(this);

                var resultListeners = new List<ResultListener>
        {
            new StatusBoxResultListener(this),
            stepResultListener  // <-- add your custom listener here
        };

                var metaData = new List<ResultParameter>
        {
            new ResultParameter("", "SN", SerialNumber, metadata: new MetaDataAttribute(false, "SN"))
        };

                source = new CancellationTokenSource();
                TestPlanRunning = true;

                TestPlanRun run = await testPlan.ExecuteAsync(resultListeners, metaData, null, source.Token);
                PlanVerdict = run.Verdict;

                TestPlanRunning = false;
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
    }

   



    }