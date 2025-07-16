using OpenTap;
using OpenTap.Diagnostic;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;

namespace FTS_OperatorGUI
{
    public class TapResultListener : ResultListener, ILogListener, IDisposable
    {
        private readonly GuiResultListener _guiListener;
        private readonly OpenTap.TraceSource _trace;
        private readonly Dictionary<string, StepInfo> _stepLookup;

        public TapResultListener(GuiResultListener guiListener, IEnumerable<StepInfo> planSteps)
        {
            _guiListener = guiListener ?? throw new ArgumentNullException(nameof(guiListener));
            _trace = OpenTap.Log.CreateSource("TestVerdict");

            if (AppSettings.EnableDebugLog)
                Debug.WriteLine("[TapResultListener] _trace initialized = " + (_trace != null));

            _stepLookup = new Dictionary<string, StepInfo>();
            foreach (var step in planSteps)
                AddStepAndChildren(step);
        }

        // Call this method to rebuild the lookup dictionary any time your PlanSteps change
        public void RefreshStepLookup(IEnumerable<StepInfo> steps)
        {
            _stepLookup.Clear();

            if (steps == null)
                return;

            foreach (var step in steps)
            {
                AddStepAndChildren(step);
            }
        }


        private void AddStepAndChildren(StepInfo step)
        {
            if (!_stepLookup.ContainsKey(step.Name))
                _stepLookup[step.Name] = step;

            foreach (var child in step.Children)
                AddStepAndChildren(child);
        }




        public void OnLogMessage(string source, TraceEventType eventType, string message)
        {
            if (AppSettings.EnableDebugLog)
                Debug.WriteLine($"[TapResultListener] OnLogMessage: {message}");

            var level = eventType switch
            {
                TraceEventType.Verbose => LogLevel.Debug,
                TraceEventType.Information => LogLevel.Info,
                TraceEventType.Warning => LogLevel.Warning,
                TraceEventType.Error => LogLevel.Error,
                _ => LogLevel.Info
            };

            _guiListener.Report(level, $"[{source}] {message}");
        }

        public void EventsLogged(IEnumerable<Event> events) { }
        public void Flush() { }
        public void Dispose() { }

        public override void OnResultPublished(Guid stepRunId, ResultTable result)
        {
            for (int i = 0; i < result.Rows; i++)
            {
                string verdict = "INFO";
                string step = "UnknownStep";
                string measure = "";
                string parameter = "";
                string details = "";

                string resultValue = null, lowerLimit = null, upperLimit = null;

                for (int c = 0; c < result.Columns.Length; c++)
                {
                    var column = result.Columns[c];
                    object val = column.Data?.GetValue(i);
                    string name = column.Name.Trim();
                    string valStr = val?.ToString() ?? "null";

                    if (name.Equals("Status", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("Level", StringComparison.OrdinalIgnoreCase))
                    {
                        verdict = valStr.ToUpperInvariant();
                    }
                    else if (name.Equals("Step", StringComparison.OrdinalIgnoreCase) ||
                             name.Equals("StepName", StringComparison.OrdinalIgnoreCase))
                    {
                        step = valStr;
                    }
                    else if (name.Equals("Parameter", StringComparison.OrdinalIgnoreCase))
                    {
                        parameter += $"{name}: {valStr}, ";
                    }
                    else if (name.Equals("Value", StringComparison.OrdinalIgnoreCase))
                    {
                        measure += $"{name}: {valStr}, ";
                        resultValue = valStr;
                    }
                    else if (name.Equals("LowerLimit", StringComparison.OrdinalIgnoreCase))
                    {
                        measure += $"{name}: {valStr}, ";
                        lowerLimit = valStr;
                    }
                    else if (name.Equals("UpperLimit", StringComparison.OrdinalIgnoreCase))
                    {
                        measure += $"{name}: {valStr}, ";
                        upperLimit = valStr;
                    }
                    else if (name.Equals("Units", StringComparison.OrdinalIgnoreCase))
                    {
                        measure += $"{name}: {valStr}, ";
                    }
                    else
                    {
                        details += $"{name}: {valStr}, ";
                    }
                }

                // Trim trailing commas
                measure = measure.TrimEnd(',', ' ');
                parameter = parameter.TrimEnd(',', ' ');
                details = details.TrimEnd(',', ' ');

                // Log to file
                _trace.TraceEvent(LogEventType.Information, 0,
                    "VERDICT: {0} | MEAS: {1} {2} |  STEP: {3}  | DETAILS: {4}",
                    verdict, measure, parameter, step, details);

                // Send to GUI log
                _guiListener.Report(LogLevel.Info, $"[{verdict}] {step} - {measure} {parameter}");

                Debug.WriteLine($"[RESULT] Incoming step name: '{step}'");
                Debug.WriteLine("[LOOKUP] Available StepInfo names:");
                foreach (var key in _stepLookup.Keys)
                    Debug.WriteLine($"- '{key}'");

                // Update StepInfo model
                if (_stepLookup.TryGetValue(step, out var stepInfo))
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        stepInfo.ResultValue = resultValue;
                        stepInfo.LowerLimit = lowerLimit;
                        stepInfo.UpperLimit = upperLimit;
                        stepInfo.Passed = verdict == "PASS";
                    });
                }
                else
                {
                    if (AppSettings.EnableDebugLog)
                        Debug.WriteLine($"⚠️ StepInfo not found for step name: {step}");
                }
            }
        }
    }
}
