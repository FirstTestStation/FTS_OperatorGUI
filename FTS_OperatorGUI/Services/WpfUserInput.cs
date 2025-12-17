using FTS_OperatorGUI.Controls;
using MaterialDesignThemes.Wpf;
using OpenTap;
using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace FTS_OperatorGUI
{
    public class WpfUserInput : IUserInputInterface
    {
        public string? LastSerialNumber { get; private set; }

        public void RequestUserInput(object settings, TimeSpan timeout, bool repeat)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                // Ensure MainWindow and DialogHost exist
                if (Application.Current.MainWindow is not Window mainWindow ||
                    mainWindow.FindName("MainDialogHost") is not MaterialDesignThemes.Wpf.DialogHost host)
                {
#if DEBUG
                    Debug.WriteLine("DialogHost 'MainDialogHost' not found.");
#endif
                    return;
                }

                // -------------------------------------------------------------------
                // 🔹 SerialNumber Handling
                // -------------------------------------------------------------------
                if (settings.GetType().GetProperty("SerialNumber") is PropertyInfo snProp)
                {
                    string? currentValue = snProp.GetValue(settings)?.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(currentValue))
                    {
#if DEBUG
                        Debug.WriteLine($"🔹 SerialNumber already present: {currentValue}");
#endif
                        return;
                    }

                    string? serial = (mainWindow.DataContext is TestPlanModel tm) ? tm.SerialNumber?.Trim() : null;
                    serial ??= LastSerialNumber;

                    if (!string.IsNullOrWhiteSpace(serial))
                    {
#if DEBUG
                        Debug.WriteLine($"✅ Using SerialNumber: {serial}");
#endif
                        snProp.SetValue(settings, serial);
                        return;
                    }

                    // Ask user via dialog
                    var serialControl = new SerialNumberControl();
                    string? serialResult = null;

                    var frameSN = new DispatcherFrame();
                    _ = host.ShowDialog(serialControl).ContinueWith(t =>
                    {
                        if (t.Result is string s && !string.IsNullOrWhiteSpace(s))
                            serialResult = s;
                        frameSN.Continue = false;
                    });

                    Dispatcher.PushFrame(frameSN);

                    if (!string.IsNullOrWhiteSpace(serialResult))
                    {
                        snProp.SetValue(settings, serialResult);
                        LastSerialNumber = serialResult;

                        if (mainWindow.DataContext is TestPlanModel tm2)
                        {
                            tm2.SerialNumber = serialResult;
#if DEBUG
                            Debug.WriteLine($"🔄 Synced SerialNumber to MainWindow: {serialResult}");
#endif
                        }
                    }

                    return;
                }
                // -------------------------------------------------------------------
                // 🔹 Standard Dialog (existing code)
                // -------------------------------------------------------------------
                var messageProp = settings.GetType().GetProperty("Message");
                var buttonsProp = settings.GetType().GetProperty("Buttons");
                var pictureProp = settings.GetType().GetProperty("Picture");

                if (messageProp == null || buttonsProp == null)
                {
#if DEBUG
                    Debug.WriteLine("⚠️ Unknown input request – no handler found.");
#endif
                    return;
                }

                string message = messageProp.GetValue(settings)?.ToString() ?? "";
                object? rawButtons = buttonsProp.GetValue(settings);
                string buttonName = rawButtons?.ToString() ?? "";

                DialogButtons dialogButtons = buttonName switch
                {
                    "Ok" => DialogButtons.Ok,
                    "Cancel" => DialogButtons.Cancel,
                    "OkCancel" => DialogButtons.OkCancel,
                    "Yes" => DialogButtons.Yes,
                    "No" => DialogButtons.No,
                    "YesNo" => DialogButtons.YesNo,
                    "Abort" => DialogButtons.Abort,
                    "Retry" => DialogButtons.Retry,
                    "Ignore" => DialogButtons.Ignore,
                    _ => DialogButtons.None
                };

                string? picturePath = (pictureProp?.GetValue(settings) as OpenTap.Picture)?.Source;

                var dialogControl = new StandardDialogControl(picturePath ?? "", message, dialogButtons);

                // Start countdown BEFORE pushing frame
                dialogControl.StartCountdown(timeout);

                var dialogWindow = new Window
                {
                    Content = dialogControl,
                    Owner = mainWindow,
                    SizeToContent = SizeToContent.WidthAndHeight,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    WindowStyle = WindowStyle.ToolWindow,
                    ShowInTaskbar = false
                };

                var frame = new DispatcherFrame();
                dialogWindow.Closed += (s, e) => frame.Continue = false;

                dialogWindow.Show();
                Dispatcher.PushFrame(frame);


                DialogButton clicked = dialogControl.Result ?? DialogButton.None;
#if DEBUG
                Debug.WriteLine($"DialogButton clicked: {clicked}");
#endif

                // Handle enum input
                PropertyInfo? targetProp = buttonName switch
                {
                    "YesNo" => settings.GetType().GetProperty("Input1"),
                    "OkCancel" => settings.GetType().GetProperty("Input2"),
                    _ => null
                };

                if (targetProp != null && targetProp.PropertyType.IsEnum)
                {
                    string enumName = buttonName switch
                    {
                        "YesNo" => clicked == DialogButton.Yes ? "Yes" : "No",
                        "OkCancel" => clicked == DialogButton.Ok ? "Ok" : "Cancel",
                        _ => clicked.ToString() ?? "None"
                    };

                    try
                    {
                        object enumValue = Enum.Parse(targetProp.PropertyType, enumName);
                        targetProp.SetValue(settings, enumValue);
#if DEBUG
                        Debug.WriteLine($"✅ Stored {enumName} in {targetProp.Name}");
#endif
                    }
                    catch (Exception ex)
                    {
#if DEBUG
                        Debug.WriteLine($"❌ Failed to set {targetProp.Name}: {ex.Message}");
#endif
                    }
                }
            });
        }
    }
}
