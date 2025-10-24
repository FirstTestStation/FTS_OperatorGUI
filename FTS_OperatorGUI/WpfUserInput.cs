using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using MaterialDesignThemes.Wpf;
using OpenTap;

namespace FTS_OperatorGUI.Services
{
    public class WpfUserInput : IUserInputInterface
    {
        // Keep track of last entered serial number (for re-test)
        public string LastSerialNumber { get; private set; }

        public void RequestUserInput(object settings, TimeSpan timeout, bool repeat)
        {
           
            Debug.WriteLine("On RequestUserInput");

            Application.Current.Dispatcher.Invoke(() =>
            {
                var mainWindow = Application.Current.MainWindow;
                var host = mainWindow.FindName("MainDialogHost") as DialogHost;
                if (host == null)
                {
                    Debug.WriteLine("DialogHost 'MainDialogHost' not found.");
                    return;
                }

                // 🔹 Handle Picture instruction dialog
                var pictureProp = settings.GetType().GetProperty("Picture");
                var responseProp = settings.GetType().GetProperty("Response");
                var questionProp = settings.GetType().GetProperty("Question");

                if (pictureProp != null && responseProp != null)
                {
                    Debug.WriteLine("Showing Picture instruction dialog...");

                    var pic = pictureProp.GetValue(settings) as OpenTap.Picture;
                    var question = questionProp?.GetValue(settings)?.ToString() ?? "Confirm?";

                    var pictureControl = new Controls.PictureInstructionControl(pic?.Source, question);

                    string result = null;
                    var frame = new DispatcherFrame();

                    _ = host.ShowDialog(pictureControl).ContinueWith(t =>
                    {
                        if (t.Result is string r) result = r;
                        frame.Continue = false;
                    });

                    Dispatcher.PushFrame(frame);

                    // Map back to enum Response
                    if (!string.IsNullOrEmpty(result) &&
                        Enum.TryParse(responseProp.PropertyType, result, out var enumValue))
                    {
                        responseProp.SetValue(settings, enumValue);
                    }
                    else
                    {
                        Debug.WriteLine("Picture dialog cancelled or invalid response.");
                    }

                    return; // ✅ handled picture case
                }

                // 🔹 Handle SerialNumber request
                var snProp = settings.GetType().GetProperty("SerialNumber"); 
                if (snProp != null)
                {
                    var currentValue = snProp.GetValue(settings)?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(currentValue))
                    {
                        Debug.WriteLine($"🔹 SerialNumber already present in settings: {currentValue}");
                        return; // ✅ skip dialog, use existing value
                    }

                    // ... then continue with your MainWindow / LastSerialNumber checks as before
                }




                if (snProp != null)
                {
                    string serial = null;

                    // 1️⃣ Try MainWindow.TestPlanModel first
                    if (mainWindow is MainWindow mw && mw.DataContext is TestPlanModel model)
                        serial = model.SerialNumber?.Trim();

                    // 2️⃣ Fallback to LastSerialNumber (retain after fail)
                    if (string.IsNullOrWhiteSpace(serial) && !string.IsNullOrWhiteSpace(LastSerialNumber))
                        serial = LastSerialNumber;

                    if (!string.IsNullOrWhiteSpace(serial))
                    {
                        Debug.WriteLine($"✅ Using SerialNumber: {serial}");
                        snProp.SetValue(settings, serial);
                        return;
                    }

                    // 3️⃣ Otherwise, show SerialNumber dialog
                    Debug.WriteLine("Showing SerialNumber dialog (no value found)...");

                    var serialControl = new Controls.SerialNumberControl();
                    string serialResult = null;

                    var frameSN = new DispatcherFrame();
                    _ = host.ShowDialog(serialControl).ContinueWith(t =>
                    {
                        if (t.Result is string sn) serialResult = sn;
                        frameSN.Continue = false;
                    });

                    Dispatcher.PushFrame(frameSN);

                    if (!string.IsNullOrWhiteSpace(serialResult))
                    {
                        // Save for current test step
                        snProp.SetValue(settings, serialResult);

                        // Save globally for re-test if needed
                        LastSerialNumber = serialResult;

                        // Sync back to MainWindow.TestPlanModel
                        if (mainWindow is MainWindow mw2 && mw2.DataContext is TestPlanModel model2)
                        {
                            model2.SerialNumber = serialResult;
                            Debug.WriteLine($"🔄 Synced SerialNumber back to MainWindow: {serialResult}");
                        }
                    }

                    return;
                }

                Debug.WriteLine("⚠️ Unknown input request – no handler found.");
            });
        }

        /// <summary>
        /// Call this after the test step completes to clear or retain the serial number.
        /// </summary>
        public void OnTestCompleted(Verdict result)
        {
            if (result == Verdict.Pass)
            {
                // Clear serial number after successful test
                LastSerialNumber = null;

                if (Application.Current.MainWindow is MainWindow mw && mw.DataContext is TestPlanModel model)
                    model.SerialNumber = string.Empty;

                Debug.WriteLine("✅ Test passed → serial number cleared.");
            }
            else if (result == Verdict.Fail)
            {
                Debug.WriteLine($"⚠️ Test failed → retaining serial number: {LastSerialNumber}");
            }
        }
    }
}
