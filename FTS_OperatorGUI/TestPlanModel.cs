using FTS_OperatorGUI;
using OpenTap;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Diagnostics;
using System.Collections.ObjectModel;
using FTS_OperatorGUI;


namespace FTS_OperatorGUI
{
    public class StepInfo  // ✅ Top-level class, visible to XAML
    {
        public int StepNumber { get; set; }  // Add this
        public string Name { get; set; }
        public string StepType { get; set; }
        public ObservableCollection<StepInfo> Children { get; set; } = new ObservableCollection<StepInfo>();
    }

    public class TestPlanModel : INotifyPropertyChanged
    {

        public ObservableCollection<StepInfo> PlanSteps { get; } = new ObservableCollection<StepInfo>();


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
                RaisePropertyChanged(nameof(TestPlanDisplayName)); // Notify UI to refresh display name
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
                }
            }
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
                    // Simulate failure
                    throw new InvalidOperationException("Simulated plugin discovery failure", ex);
                }

                //  await PluginManager.SearchAsync();

                TestPlan testPlan = null; // Declare and initialize the testPlan variable


                try
                {
                    Debug.WriteLine($"TestPlanPath: {TestPlanPath}");
                    testPlan = TestPlan.Load(TestPlanPath); // Assign the loaded test plan to the variable
                }
                catch (OpenTap.TestPlan.PlanLoadException ex)
                {
                    StatusText = $"Failed to load test plan: {ex.Message}";
                    Debug.WriteLine(ex.ToString());
                    return; // Exit the method if the test plan fails to load
                }

                PlanVerdict = Verdict.Inconclusive;

                var resultListeners = new List<ResultListener>
            {
            new StatusBoxResultListener(this)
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