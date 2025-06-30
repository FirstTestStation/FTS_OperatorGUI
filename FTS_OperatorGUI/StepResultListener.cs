using ControlzEx.Standard;
using OpenTap;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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

        public override void OnTestStepRunCompleted(TestStepRun stepRun)
        {
            if (stepRun == null || string.IsNullOrEmpty(stepRun.TestStepName))
                return;

            if (_stepLookup.TryGetValue(stepRun.TestStepName, out var stepInfo))
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    stepInfo.Passed = (stepRun.Verdict == Verdict.Pass);
                });
            }
            else
            {
                Debug.WriteLine($"⚠️ Step '{stepRun.TestStepName}' not found in step lookup.");
            }
        }

        public override void OnResultPublished(Guid stepRunId, ResultTable result)
        {
            if (result == null || string.IsNullOrEmpty(result.Name))
                return;

            if (_stepLookup.TryGetValue(result.Name, out var stepInfo))
            {
                var firstColumn = result.Columns.FirstOrDefault();
                if (firstColumn != null && firstColumn.Data != null)
                {
                    var value = firstColumn.Data.Cast<object>().FirstOrDefault();
                    string formatted = value?.ToString();

                    // Application.Current.Dispatcher.Invoke(() =>
                    // {
                    //     stepInfo.Measurement = formatted ?? "(No Value)";
                    // });
                }
            }
            else
            {
                Debug.WriteLine($"⚠️ Result for unknown step: {result.Name}");
            }
        }
    }
}
