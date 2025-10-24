using MaterialDesignThemes.Wpf;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace FTS_OperatorGUI.Controls
{
    public partial class SerialNumberControl : UserControl
    {
        public string SerialNumber { get; private set; }

        public SerialNumberControl()
        {
            InitializeComponent();
            Loaded += (s, e) => SerialNumberTextBox.Focus();
        }

        /// <summary>
        /// Pre-fill serial number in the TextBox.
        /// </summary>
        public void SetSerialNumber(string value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                SerialNumber = value;
                SerialNumberTextBox.Text = value;
                SerialNumberTextBox.CaretIndex = value.Length;
            }
        }

        /// <summary>
        /// Show dialog and block until user enters serial number.
        /// </summary>
        public string ShowDialogBlocking()
        {
            string result = null;

            if (Application.Current.MainWindow.FindName("MainDialogHost") is DialogHost host)
            {
                var frame = new DispatcherFrame();

                _ = host.ShowDialog(this).ContinueWith(t =>
                {
                    if (t.Result is string sn && !string.IsNullOrWhiteSpace(sn))
                        result = sn;

                    frame.Continue = false; // unblock
                });

                Dispatcher.PushFrame(frame); // block until dialog closes
            }
            else
            {
                throw new Exception("MainDialogHost not found.");
            }

            return result;
        }

        private void SerialNumberTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                ConfirmSerial();
            }
        }

        private void GenerateButton_Click(object sender, RoutedEventArgs e)
        {
            SerialNumberTextBox.Text = $"{DateTime.Now:yyMMddHHmmss}";
            ConfirmSerial();
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            ConfirmSerial();
        }

        private void ConfirmSerial()
        {
            SerialNumber = SerialNumberTextBox.Text.Trim();

            if (string.IsNullOrEmpty(SerialNumber))
            {
                MainWindow.Instance.ShowCustomPopup("Error: Serial number cannot be empty");
                return;
            }

            Debug.WriteLine($"Serial Number entered: {SerialNumber}");

            if (Application.Current.MainWindow.FindName("MainDialogHost") is DialogHost host)
            {
                DialogHost.CloseDialogCommand.Execute(SerialNumber, host);
            }
        }
    }
}
