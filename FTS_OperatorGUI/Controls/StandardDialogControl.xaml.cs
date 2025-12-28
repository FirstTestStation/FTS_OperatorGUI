using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FTS_OperatorGUI.Controls
{
    public partial class StandardDialogControl : UserControl
    {
        private const int CountdownDisplayThresholdSeconds = 600;

        private DispatcherTimer? _timer;
        private int _secondsLeft;
        public DialogButton? Result { get; private set; }

        public StandardDialogControl(string picturePath, string message, DialogButtons buttons)
        {
            InitializeComponent();

            // MESSAGE
            MessageBlock.Text = message;

            // PICTURE
            if (!string.IsNullOrWhiteSpace(picturePath) && File.Exists(picturePath))
            {
                InstructionImage.Source = new BitmapImage(new Uri(picturePath));
                InstructionImage.Visibility = Visibility.Visible;
            }
            else
            {
                InstructionImage.Visibility = Visibility.Collapsed;
            }

            // BUTTONS
            CreateButtons(buttons);
        }

        /// <summary>
        /// Creates buttons based on flag enum DialogButtons.
        /// </summary>
        private void CreateButtons(DialogButtons buttons)
        {
            ButtonsPanel.Children.Clear();

            void AddButtonIfFlag(DialogButtons flag, DialogButton b)
            {
                if (buttons.HasFlag(flag))
                {
                    var btn = new Button
                    {
                        Content = b.ToString(),
                        MinWidth = 100,
                        Margin = new Thickness(5),
                        Padding = new Thickness(10, 5, 10, 5)
                    };
                    btn.Click += (s, e) => OnButtonClicked(b);
                    ButtonsPanel.Children.Add(btn);
                }
            }

            AddButtonIfFlag(DialogButtons.Ok, DialogButton.Ok);
            AddButtonIfFlag(DialogButtons.Cancel, DialogButton.Cancel);
            AddButtonIfFlag(DialogButtons.Yes, DialogButton.Yes);
            AddButtonIfFlag(DialogButtons.No, DialogButton.No);
            AddButtonIfFlag(DialogButtons.Abort, DialogButton.Abort);
            AddButtonIfFlag(DialogButtons.Retry, DialogButton.Retry);
            AddButtonIfFlag(DialogButtons.Ignore, DialogButton.Ignore);

            // Fallback if no buttons are set
            if (ButtonsPanel.Children.Count == 0)
            {
                var btn = new Button { Content = "Ok", MinWidth = 100 };
                btn.Click += (s, e) => OnButtonClicked(DialogButton.Ok);
                ButtonsPanel.Children.Add(btn);
            }
        }

        public void SetResult(DialogButton result)
        {
            Result = result;
        }




        private void OnButtonClicked(DialogButton button)
        {
            Result = button;

            // Closing a DialogHost dialog
            var window = Window.GetWindow(this);
            if (window != null)
            {
                window.Close();
            }
        }

        public void StartCountdown(TimeSpan timeout)
        {
            int totalSeconds = (int)Math.Ceiling(timeout.TotalSeconds);

            // Hide countdown if timeout is very large
            if (totalSeconds <= 0 || totalSeconds > CountdownDisplayThresholdSeconds)
            {
                CountdownText.Visibility = Visibility.Collapsed;
                return;
            }

            CountdownText.Visibility = Visibility.Visible;
            _secondsLeft = (int)Math.Ceiling(timeout.TotalSeconds);
            CountdownText.Text = $"Time left: {_secondsLeft}s";

            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _timer.Tick += (s, e) =>
            {
                _secondsLeft--;
                if (_secondsLeft <= 0)
                {
                    _timer.Stop();
                    CountdownText.Text = "Time expired!";
                    Window.GetWindow(this)?.Close();
                    Result = DialogButton.Cancel; // or default fail action
                }
                else
                {
                    CountdownText.Text = $"Time left: {_secondsLeft}s";
                }
            };
            _timer.Start();
        }
    }

    }
