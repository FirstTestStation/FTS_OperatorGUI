using System.Windows;

namespace FTS_OperatorGUI
{
    public partial class CustomMessageBox : Window
    {
        // Property to easily set the message from the calling window
        public string CustomMessage
        {
            get => MessageText.Text;
            set => MessageText.Text = value;
        }

        public CustomMessageBox()
        {
            InitializeComponent();
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            // Close the window when the button is clicked
            this.Close();
        }
    }
}