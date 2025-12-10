using OpenTap;
using System.Diagnostics;
using System.Windows;

namespace FTS_OperatorGUI
{
    public class StepResultListener : ResultListener
    {
        private readonly TestPlanModel _testPlanModel;
        private readonly Dictionary<string, StepInfo> _stepLookup;

        public StepResultListener(TestPlanModel model)
        {
            _testPlanModel = model;
            _stepLookup = new Dictionary<string, StepInfo>();
            this.Name = "StepList";

            foreach (var step in _testPlanModel.PlanSteps)
                AddStepAndChildren(step);
        }

        private void AddStepAndChildren(StepInfo step)
        {
            if (!_stepLookup.ContainsKey(step.Name))
                _stepLookup[step.Name] = step;

            foreach (var child in step.Children)
                AddStepAndChildren(child);
        }

        public enum TestStatus
        {
            NotSet = 0,  // No verdict yet
            Passed = 1,  // Test passed
            Failed = 2,  // Test failed
            Other = 3  // Any other custom state
        }

        public override void OnTestStepRunCompleted(TestStepRun stepRun)
        {
            if (stepRun == null)
                return;

            if (string.IsNullOrEmpty(stepRun.TestStepName))
            {
                if (AppSettings.EnableDebugLog)
                    Debug.WriteLine("⚠️ stepRun.TestStepName is null or empty.");
                return;
            }

            if (_stepLookup == null)
            {
                Debug.WriteLine("⚠️ _stepLookup is null!");
                return;
            }

            if (!_stepLookup.TryGetValue(stepRun.TestStepName, out var stepInfo) || stepInfo == null)
            {
                if (AppSettings.EnableDebugLog)
                    Debug.WriteLine($"⚠️ Step '{stepRun.TestStepName}' not found in step lookup or stepInfo is null.");
                return;
            }

            // Use Dispatcher safely
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null)
            {
                if (AppSettings.EnableDebugLog)
                    Debug.WriteLine("⚠️ Application.Current.Dispatcher is null!");
                return;
            }

            dispatcher.Invoke(() =>
            {
                try
                {
                    // Mark executed
                    stepInfo.Executed = true;

                    // Set verdict safely
                    switch (stepRun.Verdict)
                    {
                        case Verdict.NotSet:
                            stepInfo.TestStatus = (int?)TestStatus.NotSet;
                            stepInfo.Passed = null;
                            break;
                        case Verdict.Pass:
                            stepInfo.TestStatus = (int?)TestStatus.Passed;
                            stepInfo.Passed = true;
                            break;
                        case Verdict.Fail:
                            stepInfo.TestStatus = (int?)TestStatus.Failed;
                            stepInfo.Passed = false;
                            break;
                        default:
                            stepInfo.TestStatus = (int?)TestStatus.Other;
                            stepInfo.Passed = null;
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"⚠️ Exception updating stepInfo: {ex}");
                }
            });
        }




        public override void OnResultPublished(Guid stepRunId, ResultTable result)
        {
            if (result == null || string.IsNullOrEmpty(result.Name))
                return;

            if (_stepLookup.TryGetValue(result.Name, out var stepInfo))
            {
                var firstColumn = result.Columns.FirstOrDefault();
                if (firstColumn?.Data != null)
                {
                    object? value = firstColumn.Data.Cast<object?>().FirstOrDefault();
                    string? formatted = value?.ToString();

                    // Use 'formatted' safely here
                }
            }
            else
            {
                if (AppSettings.EnableDebugLog)
                    Debug.WriteLine($"⚠️ Result for unknown step: {result.Name}");
            }
        }
    }
}
