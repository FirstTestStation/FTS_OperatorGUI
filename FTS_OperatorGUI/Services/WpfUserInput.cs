using FTS_OperatorGUI.Controls;
using OpenTap;
using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using FTS_OperatorGUI.Models;
using System.IO;

namespace FTS_OperatorGUI.Services
{
    public class WpfUserInput : IUserInputInterface
    {
        public string? LastSerialNumber { get; private set; }

        public void RequestUserInput(object settings, TimeSpan timeout, bool repeat)
        {
            var tapThread = TapThread.Current;
            if (tapThread == null) return;

            Application.Current.Dispatcher.Invoke(() =>
            {
                if (Application.Current.MainWindow is not Window mainWindow)
                    return;

                var model = mainWindow.DataContext as TestPlanModel;
                var settingsType = settings.GetType();

                // -----------------------------------------------------------------
                // 1. SERIAL NUMBER LOGIC (Highest Priority)
                // -----------------------------------------------------------------
                PropertyInfo? snProp = settingsType.GetProperty("SerialNumber");
                if (snProp != null)
                {
                    string? settingsSerial = snProp.GetValue(settings)?.ToString()?.Trim();
                    string? guiSerial = model?.SerialNumber?.Trim();

                    // IF SERIAL IS ALREADY SET: Sync and exit silently (No dialogs)
                    if (!string.IsNullOrWhiteSpace(settingsSerial) || !string.IsNullOrWhiteSpace(guiSerial))
                    {
                        string final = !string.IsNullOrWhiteSpace(guiSerial) ? guiSerial : settingsSerial!;
                        snProp.SetValue(settings, final);
                        if (model != null) model.SerialNumber = final;
                        return; // 🛑 EXIT: Do not show ANY dialog
                    }

                    // IF SERIAL IS MISSING: Show the Serial Input Box
                    var serialControl = new SerialNumberControl();
                    // (LastSerialNumber is NOT set here so the box starts empty)

                    string? serialResult = serialControl.ShowDialogBlocking();

                    if (!string.IsNullOrWhiteSpace(serialResult))
                    {
                        snProp.SetValue(settings, serialResult);
                        LastSerialNumber = serialResult;
                        if (model != null) model.SerialNumber = serialResult;
                    }

                    return; // 🛑 EXIT: After entering Serial, do not show the "No Message" box
                }

                // -----------------------------------------------------------------
                // 2. MESSAGE & PICTURE LOGIC (Only runs if no Serial property exists)
                // -----------------------------------------------------------------
                PropertyInfo? msgProp = settingsType.GetProperty("Message");
                PropertyInfo? picProp = settingsType.GetProperty("Picture");

                // If this isn't a message step either, just get out
                if (msgProp == null && picProp == null) return;

                string message = msgProp?.GetValue(settings)?.ToString() ?? "No message provided";

                // Find Picture Path
                string? picturePath = null;
                if (model != null && picProp?.GetValue(settings) is OpenTap.Picture pic && !string.IsNullOrWhiteSpace(pic.Source))
                {
                    string picFile = Path.GetFileName(pic.Source);
                    if (!string.IsNullOrEmpty(model.TestPlanPath))
                        picturePath = FileSearchHelper.SearchFileUpAndDown(model.TestPlanPath, picFile, "Pictures");
                }

                // Setup Buttons
                string buttonName = settingsType.GetProperty("Buttons")?.GetValue(settings)?.ToString() ?? "Ok";
                DialogButtons dialogButtons = buttonName switch
                {
                    "Ok" => DialogButtons.Ok,
                    "OkCancel" => DialogButtons.OkCancel,
                    "YesNo" => DialogButtons.YesNo,
                    _ => DialogButtons.Ok
                };

                // Create and Show Standard Dialog
                var dialogControl = new StandardDialogControl(picturePath ?? "", message, dialogButtons);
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
                window.Closed += (_, _) => frame.Continue = false;

                // Handle Abort during wait
                tapThread.AbortToken.Register(() =>
                    Application.Current.Dispatcher.BeginInvoke(() => { if (window.IsVisible) window.Close(); }));

                window.Show();
                Dispatcher.PushFrame(frame);

                // Map Result back to Input1/Input2 properties
                PropertyInfo? targetProp = buttonName == "YesNo" ? settingsType.GetProperty("Input1") : settingsType.GetProperty("Input2");
                if (targetProp != null && targetProp.PropertyType.IsEnum)
                {
                    try
                    {
                        string resultStr = (buttonName == "YesNo")
                            ? (dialogControl.Result == DialogButton.Yes ? "Yes" : "No")
                            : (dialogControl.Result == DialogButton.Ok ? "Ok" : "Cancel");

                        targetProp.SetValue(settings, Enum.Parse(targetProp.PropertyType, resultStr));
                    }
                    catch { /* Ignore parse errors */ }
                }
            });
        }
    }
}