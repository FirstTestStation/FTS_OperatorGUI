using FTS_OperatorGUI.Controls;
using OpenTap;
using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using FTS_OperatorGUI.Models;


namespace FTS_OperatorGUI.Services
{
    public class WpfUserInput : IUserInputInterface
    {
        public string? LastSerialNumber { get; private set; }

        public void RequestUserInput(object settings, TimeSpan timeout, bool repeat)
        {
#if DEBUG
            Debug.WriteLine("[WpfUserInput] ENTER");
#endif
            var tapThread = TapThread.Current;
            if (tapThread == null)
            {
#if DEBUG
                Debug.WriteLine("[WpfUserInput] TapThread.Current is null");
#endif
                return;
            }

            Application.Current.Dispatcher.Invoke(() =>
            {
                if (Application.Current.MainWindow is not Window mainWindow)
                    return;

                // -----------------------------------------
                // 🔹 SerialNumber Handling
                // -----------------------------------------
                if (settings.GetType().GetProperty("SerialNumber") is PropertyInfo snProp)
                {
                    string? currentValue = snProp.GetValue(settings)?.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(currentValue))
                        return; // already set

                    var serialControl = new SerialNumberControl();

                    // Pre-fill last serial if available
                    if (!string.IsNullOrEmpty(LastSerialNumber))
                        serialControl.SetSerialNumber(LastSerialNumber);

                    string? serialResult = serialControl.ShowDialogBlocking();

                    if (!string.IsNullOrWhiteSpace(serialResult))
                    {
                        snProp.SetValue(settings, serialResult);
                        LastSerialNumber = serialResult;

                        if (mainWindow.DataContext is TestPlanModel tm)
                            tm.SerialNumber = serialResult;

#if DEBUG
                        Debug.WriteLine($"🔄 SerialNumber stored: {serialResult}");
#endif
                    }

                    return; // SerialNumber handled, skip standard dialog
                }

                // -----------------------------------------
                // 🔹 Standard Dialog Handling
                // -----------------------------------------
                string message = settings.GetType().GetProperty("Message")?.GetValue(settings)?.ToString()
                                 ?? "No message provided";

                string buttonName = settings.GetType().GetProperty("Buttons")?.GetValue(settings)?.ToString()
                                    ?? "YesNo";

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
                    _ => DialogButtons.YesNo
                };

                var pictureProp = settings.GetType().GetProperty("Picture");
                string? picturePath = null;

                if (mainWindow.DataContext is TestPlanModel tmModel &&
                    pictureProp?.GetValue(settings) is OpenTap.Picture pic &&
                    !string.IsNullOrWhiteSpace(pic.Source))
                {
                    string picFile = System.IO.Path.GetFileName(pic.Source);

                    if (!string.IsNullOrEmpty(tmModel.TestPlanPath))
                        picturePath = FileSearchHelper.SearchFileUpAndDown(tmModel.TestPlanPath, picFile, "Pictures");
                }

                var dialogControl = new StandardDialogControl(
                    picturePath ?? "",
                    message,
                    dialogButtons
                );

                dialogControl.StartCountdown(timeout);

                var window = new Window
                {
                    Content = dialogControl,
                    Owner = mainWindow,
                    SizeToContent = SizeToContent.WidthAndHeight,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    WindowStyle = WindowStyle.ToolWindow,
                    ShowInTaskbar = false
                };

                var frame = new DispatcherFrame();

                tapThread.AbortToken.Register(() =>
                {
                    Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (window.IsVisible)
                            window.Close();
                        frame.Continue = false;
                    }));
                });

                window.Closed += (_, _) => frame.Continue = false;

                window.Show();
                Dispatcher.PushFrame(frame);

#if DEBUG
                Debug.WriteLine($"[WpfUserInput] Dialog result = {dialogControl.Result}");
#endif

                // Map result to enum if needed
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
                        "YesNo" => dialogControl.Result == DialogButton.Yes ? "Yes" : "No",
                        "OkCancel" => dialogControl.Result == DialogButton.Ok ? "Ok" : "Cancel",
                        _ => dialogControl.Result.ToString() ?? "None"
                    };

                    try
                    {
                        object enumValue = Enum.Parse(targetProp.PropertyType, enumName);
                        targetProp.SetValue(settings, enumValue);
#if DEBUG
                        Debug.WriteLine($"[WpfUserInput] ✅ Stored {enumName} in {targetProp.Name}");
#endif
                    }
                    catch (Exception ex)
                    {
#if DEBUG
                        Debug.WriteLine($"[WpfUserInput] ❌ Failed to set {targetProp.Name}: {ex.Message}");
#else
                        _ = ex; // This "uses" the variable to silence the warning
#endif
                    }
                }
            });
        }
    }
}
