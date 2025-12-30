// App.xaml.cs
using FTS_OperatorGUI.Services;
using System.Windows;

namespace FTS_OperatorGUI
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                OpenTap.UserInput.SetInterface(new WpfUserInput());
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.ToString(),
                    "Startup Exception",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

    }
}
