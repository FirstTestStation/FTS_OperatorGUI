using OpenTap;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using FTS_OperatorGUI.Models;

namespace FTS_OperatorGUI.Services
{
    public class StepResultListener : ResultListener
    {
        private readonly TestPlanModel _testPlanModel;
        private readonly Dictionary<string, StepInfo> _stepLookup;

        public StepResultListener(TestPlanModel model)
        {
            _testPlanModel = model ?? throw new ArgumentNullException(nameof(model));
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
            NotSet = 0,
            Passed = 1,
            Failed = 2,
            Other = 3
        }

        public override void OnTestStepRunCompleted(TestStepRun stepRun)
        {
            if (stepRun == null)
                return;

            if (string.IsNullOrEmpty(stepRun.TestStepName))
            {
#if DEBUG
                Debug.WriteLine("⚠️ stepRun.TestStepName is null or empty.");
#endif
                return;
            }
           

            if (!_stepLookup.TryGetValue(stepRun.TestStepName, out var stepInfo) || stepInfo == null)
            {
#if DEBUG
                Debug.WriteLine($"⚠️ Step '{stepRun.TestStepName}' not found in step lookup or stepInfo is null.");
                Debug.WriteLine($"_stepLookup contains: {string.Join(", ", _stepLookup.Keys)}");
#endif
                return;
            }

            // Debug output for verification
#if DEBUG
            Debug.WriteLine($"➡️ OnTestStepRunCompleted called for step: '{stepRun.TestStepName}', Verdict: {stepRun.Verdict}");

            Debug.WriteLine($"StepRun: {stepRun.TestStepName}");
            Debug.WriteLine($"StepType: {stepRun.TestStepTypeName}");
            Debug.WriteLine($"Verdict: {stepRun.Verdict}");
            Debug.WriteLine($"Parameters count: {stepRun.Parameters?.Count ?? 0}");
#endif



            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null)
            {
#if DEBUG
                Debug.WriteLine("⚠️ Application.Current.Dispatcher is null!");
#endif
                return;
            }

            dispatcher.Invoke(() =>
            {
                try
                {
                    // Mark executed
                    stepInfo.Executed = true;

                    // Set TestStatus based on Verdict
                    stepInfo.TestState = stepRun.Verdict switch
                    {
                        Verdict.NotSet => (int)TestStatus.NotSet,
                        Verdict.Pass => (int)TestStatus.Passed,
                        Verdict.Fail => (int)TestStatus.Failed,
                        _ => (int)TestStatus.Other
                    };


                    // Debug log
#if DEBUG
                    Debug.WriteLine($"💡 Updated StepInfo: Name='{stepInfo.Name}', TestStatus={stepInfo.TestState}");
#endif
                }
                catch (Exception ex)
                {
#if DEBUG
                    Debug.WriteLine($"⚠️ Exception updating StepInfo for '{stepRun.TestStepName}': {ex}");
#else
                    _ = ex; // This "uses" the variable to silence the warning
#endif
                }
            });
        }

        public override void OnResultPublished(Guid stepRunId, ResultTable result)
        {
            if (result == null || string.IsNullOrEmpty(result.Name))
                return;

            if (!_stepLookup.TryGetValue(result.Name, out var stepInfo) || stepInfo == null)
            {
#if DEBUG
                Debug.WriteLine($"⚠️ Result for unknown step: {result.Name}");
#endif
                return;
            }

            var firstColumn = result.Columns.FirstOrDefault();
            if (firstColumn?.Data != null)
            {
                object? value = firstColumn.Data.Cast<object?>().FirstOrDefault();
                string? formatted = value?.ToString();
                stepInfo.ResultValue = formatted ?? string.Empty;

#if DEBUG
                Debug.WriteLine($"📊 Result published for '{stepInfo.Name}': {stepInfo.ResultValue}");
#endif
            }
        }
    }
}
