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

            // Fully qualify OpenTap.UserInput to avoid collisions with your namespaces
            OpenTap.UserInput.SetInterface(new WpfUserInput());
        }
    }
}
