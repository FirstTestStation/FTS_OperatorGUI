using FTS_OperatorGUI.Controls;
using OpenTap;
using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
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
                var messageProp = settings.GetType().GetProperty("Message");
                var buttonsProp = settings.GetType().GetProperty("Buttons");
                var pictureProp = settings.GetType().GetProperty("Picture");

                if (messageProp == null || buttonsProp == null)
                {
                    Debug.WriteLine("⚠️ Unknown input request – no handler found.");
                    return;
                }

                string message = messageProp.GetValue(settings)?.ToString() ?? "";
                object? rawButtons = buttonsProp.GetValue(settings); // nullable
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
                var dialogWindow = new Window
                {
                    Content = dialogControl,
                    Owner = Application.Current.MainWindow,
                    SizeToContent = SizeToContent.WidthAndHeight,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    WindowStyle = WindowStyle.ToolWindow,
                    ShowInTaskbar = false
                };

                var frame = new DispatcherFrame();
                dialogWindow.Closed += (s, e) => frame.Continue = false;

                // Optional timeout support
                // Only use timeout if plugin actually enabled it AND value is reasonable
                var maxTimeoutMs = int.MaxValue; // max for Timer
                if (timeout.TotalMilliseconds > 0 && timeout.TotalMilliseconds < maxTimeoutMs)
                {
                    double interval = Math.Min(timeout.TotalMilliseconds, maxTimeoutMs);

                    // System.Timers.Timer to auto-close dialog
                    var timer = new System.Timers.Timer(interval)
                    {
                        AutoReset = false
                    };
                    timer.Elapsed += (s, e) =>
                    {
                        if (dialogWindow.IsVisible)
                        {
                            Application.Current.Dispatcher.Invoke(() =>
                            {
                                Debug.WriteLine($"⏱ Timeout expired ({timeout.TotalSeconds}s) → closing dialog");
                                dialogWindow.Close();
                            });
                        }
                    };
                    timer.Start();

                    // Optional: countdown visible in dialog
                    dialogControl.StartCountdown(timeout);
                }
                else
                {
                    // No timeout → hide countdown
                    dialogControl.StartCountdown(TimeSpan.Zero);
                }



                dialogWindow.Show();
                Dispatcher.PushFrame(frame);

                DialogButton clicked = dialogControl.Result ?? DialogButton.None;
                Debug.WriteLine($"DialogButton clicked (or timeout): {clicked}");

                // Determine target input property
                PropertyInfo? targetProp = buttonName switch
                {
                    "YesNo" => settings.GetType().GetProperty("Input1"),
                    "OkCancel" => settings.GetType().GetProperty("Input2"),
                    _ => null
                };

                if (targetProp == null) return;

                if (targetProp.PropertyType.IsEnum)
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
                        Debug.WriteLine($"✅ Stored {enumName} in {targetProp.Name}");
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"❌ Failed to set {targetProp.Name}: {ex.Message}");
                    }
                }
            });
        }
    }
}
