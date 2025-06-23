using OpenTap;
using System;
using System.Collections.Generic;
using System.IO;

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
            testPlanModel.StatusText = $"Test plan \"{planRun.TestPlanName}\" started\n";
        }

        public override void OnTestStepRunStart(TestStepRun stepRun)
        {
            testPlanModel.StatusText += $"Test step \"{stepRun.TestStepName}\" started\n";
        }

        public override void OnTestStepRunCompleted(TestStepRun stepRun)
        {
            testPlanModel.StatusText += $"Test step \"{stepRun.TestStepName}\" completed with verdict: {stepRun.Verdict}.\n";
        }

        public override void OnResultPublished(Guid stepRunId, ResultTable result)
        {
            base.OnResultPublished(stepRunId, result);
        }

        public override void OnTestPlanRunCompleted(TestPlanRun planRun, Stream logStream)
        {
            testPlanModel.StatusText += "********************\n";
            testPlanModel.StatusText += string.Format(
                "Test plan completed with verdict={0}!\nRun duration = {1:s\\.fff} seconds.",
                planRun.Verdict,
                planRun.Duration);
        }

    }
}