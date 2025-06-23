using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using OpenTap;
using FTS_OperatorGUI;


namespace FTS_OperatorGUI
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            DataContext = new TestPlanModel
            {
                PlanVerdict = OpenTap.Verdict.Inconclusive
            };
        }



        private void BrowsePlanButton_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                DefaultExt = ".TapPlan",
                Filter = "Test Plan (.TapPlan)|*.TapPlan"
            };

            if (dlg.ShowDialog() == true)
            {
                if (DataContext is TestPlanModel testPlanModel)
                {
                    testPlanModel.TestPlanPath = dlg.FileName;
                    testPlanModel.LoadStepInfo();  // ✅ Load step list from .TapPlan

                    Debug.WriteLine($"TestPlanPath set to: {dlg.FileName}");
                }
            }
        }

        private void SerialBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (DataContext is TestPlanModel testPlanModel && sender is TextBox tb)
            {
                testPlanModel.SerialNumber = tb.Text;
            }
        }

        private void RunPlanButton_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is TestPlanModel testPlanModel)
            {
                testPlanModel.RunTestPlan();
            }
        }

        private void AbortPlanButton_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is TestPlanModel testPlanModel)
            {
                testPlanModel.AbortTestPlan();
            }
        }

        private void StatusBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            (sender as TextBox)?.ScrollToEnd();
        }
    }
}