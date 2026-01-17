using OpenTap;
using OpenTap.Diagnostic;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Reflection.Metadata;
using System.Windows;
using FTS_OperatorGUI.Services;

namespace FTS_OperatorGUI.Services
{
    public class TapResultListener : ResultListener, ILogListener, IDisposable
    {
        private readonly GuiResultListener _guiListener;
        private readonly OpenTap.TraceSource? _trace;
        private readonly Dictionary<string, StepInfo> _stepLookup;

        public TapResultListener(GuiResultListener guiListener, IEnumerable<StepInfo> planSteps)
        {
            _guiListener = guiListener ?? throw new ArgumentNullException(nameof(guiListener));
            _trace = OpenTap.Log.CreateSource("TestVerdict");
            this.Name = "TapList";

#if DEBUG
            Debug.WriteLine("[TapResultListener] _trace initialized = " + (_trace != null));
#endif

            _stepLookup = new Dictionary<string, StepInfo>();

            if (planSteps != null)
            {
                foreach (var step in planSteps)
                    AddStepAndChildren(step);
            }
        }
        public override void OnTestStepRunCompleted(OpenTap.TestStepRun stepRun)
        {
            // 1. You put the base call here:
            base.OnTestStepRunCompleted(stepRun);
            OpenTap.Verdict verdict = stepRun.Verdict;
#if DEBUG
            Debug.WriteLine($"➡️ On TAP TestStepRunCompleted called for step: '{stepRun.TestStepName}', Verdict: {verdict}");
#endif
            _guiListener.Report(LogLevel.Info, $"[{verdict}] {stepRun.TestStepName}");
        }

       


        public void RefreshStepLookup(IEnumerable<StepInfo> steps)
        {
            _stepLookup.Clear();

            if (steps == null)
                return;

            foreach (var step in steps)
                AddStepAndChildren(step);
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
#if DEBUG
            Debug.WriteLine($"[TapResultListener] OnLogMessage: {message}");
#endif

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

        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }

        public override void OnResultPublished(Guid stepRunId, ResultTable result)
        {

            base.OnResultPublished(stepRunId, result);

            if (stepRunId == Guid.Empty)
                return; // plan-level or global result
#if DEBUG
            Debug.WriteLine( $"[TAP Listener] OnResult from step '{result.Name}', RunId={stepRunId}" );
#endif


            for (int i = 0; i < result.Rows; i++)
            {
                string verdict = "INFO";
                string step = "UnknownStep";
                string measure = "";
                string parameter = "";
                string details = "";

                string resultValue = "", lowerLimit = "", upperLimit = "";

                for (int c = 0; c < result.Columns.Length; c++)
                {
                    var column = result.Columns[c];
                    object? val = column.Data?.GetValue(i);
                    string name = column.Name.Trim();
                    string valStr = val?.ToString() ?? "null";

                    switch (name.ToLowerInvariant())
                    {
                        case "status":
                        case "level":
                            verdict = valStr.ToUpperInvariant();
                            break;

                        case "step":
                        case "stepname":
                            step = valStr;
                            break;

                        case "parameter":
                            parameter += $"{name}: {valStr}, ";
                            break;

                        case "value":
                            measure += $"{name}: {valStr}, ";
                            resultValue = valStr;
                            break;

                        case "lowerlimit":
                            measure += $"{name}: {valStr}, ";
                            lowerLimit = valStr;
                            break;

                        case "upperlimit":
                            measure += $"{name}: {valStr}, ";
                            upperLimit = valStr;
                            break;

                        case "units":
                            measure += $"{name}: {valStr}, ";
                            break;

                        default:
                            details += $"{name}: {valStr}, ";
                            break;
                    }
                }

                measure = measure.TrimEnd(',', ' ');
                parameter = parameter.TrimEnd(',', ' ');
                details = details.TrimEnd(',', ' ');

                _trace?.TraceEvent(LogEventType.Information, 0,
                    "VERDICT: {0} | MEAS: {1} {2} | STEP: {3} | DETAILS: {4}",
                    verdict, measure, parameter, step, details);

                // Add limit used when Test Fail
                if (verdict.Equals("FAIL", StringComparison.OrdinalIgnoreCase)) {
                    _guiListener.ReportLimit($"[{verdict}] {step} - {measure} {parameter}");
                }

                if (_stepLookup.TryGetValue(step, out var stepInfo))
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        stepInfo.ResultValue = resultValue;
                        stepInfo.LowerLimit = lowerLimit;
                        stepInfo.UpperLimit = upperLimit;
                        stepInfo.TestState = verdict switch
                        {
                            "PASS" => 1,  // Passed
                            "FAIL" => 2,  // Failed
                            _ => 3   // Other
                        };
                    });
                }
#if DEBUG
                Debug.WriteLine($"⚠️ StepInfo not found for step name: {step}");
#endif

            }
        }
    }
}
