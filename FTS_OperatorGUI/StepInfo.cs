using FTS_OperatorGUI;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Media;

namespace FTS_OperatorGUI
{
    public class StepInfo : INotifyPropertyChanged
    {
        private bool? passed = null;  // nullable bool: null = not run, true = pass, false = fail
        public bool? Passed
        {
            get => passed;
            set
            {
                if (passed != value)
                {
                    passed = value;
                    RaisePropertyChanged(nameof(Passed));
                    RaisePropertyChanged(nameof(IconSymbol));
                    RaisePropertyChanged(nameof(IconColor));
                }
            }
        }

        public string IconSymbol
        {
            get
            {
                if (Passed == null) return "☐";   // empty square box for not run
                return Passed.Value ? "✔" : "✘";  // checkmark or cross
            }
        }

        public Brush IconColor
        {
            get
            {
                if (Passed == null) return Brushes.Gray;      // gray for not run
                return Passed.Value ? Brushes.Green : Brushes.Red;
            }
        }

        public int StepNumber { get; set; }
        public string Name { get; set; }
        public string StepType { get; set; }
        public ObservableCollection<StepInfo> Children { get; set; } = new ObservableCollection<StepInfo>();

        private string resultValue;
        public string ResultValue
        {
            get => resultValue;
            set
            {
                if (resultValue != value)
                {
                    resultValue = value;
                    RaisePropertyChanged(nameof(ResultValue));
                }
            }
        }

        private string lowerLimit;
        public string LowerLimit
        {
            get => lowerLimit;
            set
            {
                if (lowerLimit != value)
                {
                    lowerLimit = value;
                    RaisePropertyChanged(nameof(LowerLimit));
                }
            }
        }

        private string upperLimit;
        public string UpperLimit
        {
            get => upperLimit;
            set
            {
                if (upperLimit != value)
                {
                    upperLimit = value;
                    RaisePropertyChanged(nameof(UpperLimit));
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        public void RaisePropertyChanged(string propertyName)
        {
            if (AppSettings.EnableDebugLog)
                Debug.WriteLine($"PropertyChanged: {propertyName}");
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
