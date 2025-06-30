using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using OpenTap;
using FTS_OperatorGUI;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Configuration;
using System.IO;
using MaterialDesignThemes.Wpf; // Add this namespace
using System.Windows.Threading; // Add this namespace
using System.Windows.Controls.Primitives;
using System.Threading;
using System.Windows.Documents;
using System.Drawing;
using System.Windows.Interop;




namespace FTS_OperatorGUI
{
    public partial class MainWindow : Window
    {
        private bool isDarkMode = false;
        public ObservableCollection<string> RecentTestPlans { get; set; } = new ObservableCollection<string>();


        private TestPlanModel testPlanModel;

        public MainWindow()
        {
            InitializeComponent();

            LoadRecentTestPlans();

            // ✅ Create and store the model
            testPlanModel = new TestPlanModel
            {
                PlanVerdict = OpenTap.Verdict.Inconclusive
            };

            // ✅ Use the same model for data binding
            DataContext = testPlanModel;

            // ✅ Subscribe to the event
            testPlanModel.OnStatusMessage += (msg, color) =>
            {
                Dispatcher.Invoke(() =>
                {
                    AppendMessageToRichTextBox(msg, color);
                });
            };

            // ✅ If you're using OpenTAP
            var listener = new StatusBoxResultListener(testPlanModel);
            // Engine.AddResultListener(listener); // If applicable
        }






        private void SetLightTheme_Click(object sender, RoutedEventArgs e)
        {
            ToggleTheme(false); // Light
        }

        private void SetDarkTheme_Click(object sender, RoutedEventArgs e)
        {
            ToggleTheme(true); // Dark
        }

        private void ToggleTheme(bool isDarkTheme)
        {
            var paletteHelper = new PaletteHelper();
            var theme = paletteHelper.GetTheme();

            theme.SetBaseTheme(isDarkTheme ? BaseTheme.Dark : BaseTheme.Light);

            paletteHelper.SetTheme(theme);
        }




        private void OpenMenu_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                DefaultExt = ".TapPlan",
                Filter = "Test Plan (.TapPlan)|*.TapPlan"
            };

            if (dlg.ShowDialog() == true)
            {
                string file = dlg.FileName;

                if (DataContext is TestPlanModel testPlanModel)
                {
                    testPlanModel.TestPlanPath = file;
                    testPlanModel.LoadStepInfo();

                    Debug.WriteLine($"TestPlanPath set to: {file}");

                    AddToRecentPlans(file);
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

        private bool _isRunning = false;

        // Fix: Add a call to the unused method in the RunTest_Click method to utilize it.  
        private async void RunTest_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning) return;

            if (DataContext is TestPlanModel testPlanModel)
            {
                // Check if the test plan is loaded  
                if (!testPlanModel.IsPlanLoaded)
                {
                    AppendMessageToRichTextBox("❌ Error: No test plan loaded.\n", Brushes.Red); // Utilize the unused method  
                    return;
                }

                _isRunning = true;

                // Disable the button and indicate it's running  
                PlayToggleButton.IsChecked = true;
                PlayToggleButton.IsEnabled = false;
                StopButton.IsEnabled = true;

                // Expand all tree nodes here
                ExpandAllNodes(PlanStepsTreeView);

                await Task.Run(() => testPlanModel.RunTestPlan());

                // Reset UI state after test completes  
                PlayToggleButton.IsChecked = false;
                PlayToggleButton.IsEnabled = true;
                StopButton.IsEnabled = false;

                _isRunning = false;
            }
        }


        private void AbortTest_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning && DataContext is TestPlanModel testPlanModel)
            {
                testPlanModel.AbortTestPlan();
                _isRunning = false;
                PlayToggleButton.IsChecked = false;
            }
        }




        private void StatusBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            (sender as TextBox)?.ScrollToEnd();
        }

        // Update Status Box
        private void AppendMessageToRichTextBox(string message, Brush color)
        {
            var run = new Run(message);

            if (color != null)
                run.Foreground = color;  // only set if color explicitly passed

            var paragraph = new Paragraph(run)
            {
                LineHeight = 8,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                Margin = new Thickness(0)
            };

            StatusBox.Document.Blocks.Add(paragraph);
            StatusBox.ScrollToEnd();
        }





        private void ExitMenu_Click(object sender, RoutedEventArgs e)
        {
            // Cleanly close the application
            Application.Current.Shutdown();
        }

        private void RecentPlan_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem && menuItem.Tag is string fullPath)
            {
                if (File.Exists(fullPath) && DataContext is TestPlanModel testPlanModel)
                {
                    testPlanModel.TestPlanPath = fullPath;
                    testPlanModel.LoadStepInfo();

                    Debug.WriteLine($"Recent Test Plan Loaded: {fullPath}");
                }
                else
                {
                    MessageBox.Show("Test plan file not found.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void LoadRecentTestPlans()
        {
            var saved = ConfigurationManager.AppSettings["RecentTestPlans"];

            RecentTestPlans.Clear();
            RecentMenu.Items.Clear();

            if (!string.IsNullOrEmpty(saved))
            {
                foreach (var plan in saved.Split(';'))
                {
                    if (File.Exists(plan))
                    {
                        RecentTestPlans.Add(plan);

                        var item = new MenuItem
                        {
                            Header = Path.GetFileName(plan),
                            Tag = plan
                        };
                        item.Click += RecentPlan_Click;
                        RecentMenu.Items.Add(item);
                    }
                }
            }

            // Optional: add disabled item if none found
            if (RecentMenu.Items.Count == 0)
            {
                RecentMenu.Items.Add(new MenuItem
                {
                    Header = "(No recent plans)",
                    IsEnabled = false
                });
            }
        }

        private void AddToRecentPlans(string planPath)
        {
            if (RecentTestPlans.Contains(planPath))
            {
                RecentTestPlans.Remove(planPath);
            }

            RecentTestPlans.Insert(0, planPath);

            while (RecentTestPlans.Count > 5)
            {
                RecentTestPlans.RemoveAt(RecentTestPlans.Count - 1);
            }

            var saved = string.Join(";", RecentTestPlans);
            Configuration config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
            config.AppSettings.Settings.Remove("RecentTestPlans");
            config.AppSettings.Settings.Add("RecentTestPlans", saved);
            config.Save(ConfigurationSaveMode.Modified);
            ConfigurationManager.RefreshSection("appSettings");

            // Reload menu
            LoadRecentTestPlans();
        }

        private void ExpandAllNodes(ItemsControl parent)
        {
            foreach (object item in parent.Items)
            {
                if (parent.ItemContainerGenerator.ContainerFromItem(item) is TreeViewItem tvi)
                {
                    tvi.IsExpanded = true;

                    // Recursively expand child nodes
                    if (tvi.Items.Count > 0)
                    {
                        ExpandAllNodes(tvi);
                    }
                }
            }
        }





    }
}