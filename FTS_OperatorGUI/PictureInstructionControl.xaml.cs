using System;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace FTS_OperatorGUI.Controls
{
    public partial class PictureInstructionControl : UserControl
    {
        public PictureInstructionControl(string relativeImagePath, string message)
        {
            InitializeComponent();

            MessageBlock.Text = message;

            // Get absolute path relative to executable
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string absolutePath = Path.Combine(exeDir, relativeImagePath);

            if (File.Exists(absolutePath))
            {
                InstructionImage.Source = new BitmapImage(new Uri(absolutePath, UriKind.Absolute));
            }
            else
            {
                MessageBlock.Text += $"\n⚠️ Picture not found: {absolutePath}";
            }
        }
    }
}
