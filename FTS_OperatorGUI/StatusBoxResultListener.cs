using OpenTap;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Windows.Documents;
using System.Windows.Media;
using static System.Net.Mime.MediaTypeNames;

namespace FTS_OperatorGUI
{
    class StatusBoxResultListener : ResultListener
    {
        private TestPlanModel testPlanModel;

        public StatusBoxResultListener(TestPlanModel model)
        {
            Name = "Status Box Result Listener";
            testPlanModel = model;
        }

        public override void OnTestPlanRunStart(TestPlanRun planRun)
        {
            testPlanModel.AppendStatusMessage($"Test plan \"{planRun.TestPlanName}\" started\n");

        }

        public override void OnTestStepRunStart(TestStepRun stepRun)
        {
            testPlanModel.AppendStatusMessage($"Test step \"{stepRun.TestStepName}\" started\n");

        }

        public override void OnTestStepRunCompleted(TestStepRun stepRun)
        {
            testPlanModel.AppendStatusMessage($"Test step \"{stepRun.TestStepName}\" completed with verdict: {stepRun.Verdict}.\n");
        }

        public override void OnResultPublished(Guid stepRunId, ResultTable result)
        {
            base.OnResultPublished(stepRunId, result);
        }

        public override void OnTestPlanRunCompleted(TestPlanRun planRun, Stream logStream)
        {
            string summary = string.Format(
                "********************\n\n Test plan completed with verdict={0}!\n\n Run duration = {1:s\\.fff} seconds.\n\n",
                planRun.Verdict,
                planRun.Duration);

            // Use color based on verdict
            Brush verdictColor = planRun.Verdict == Verdict.Pass ? Brushes.Green :
            planRun.Verdict == Verdict.Fail ? Brushes.Red :
            Brushes.Orange;

            testPlanModel.AppendStatusMessage(summary, verdictColor);
        }


    }

}
