using System.ComponentModel;
using System.Diagnostics;

namespace FTS_OperatorGUI
{
    public class StatusFilter : INotifyPropertyChanged
    {
        private int _count;
        private bool _isChecked;

        public string Emoji { get; set; }
        public string Label { get; set; }

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked != value)
                {
                    _isChecked = value;
                    RaisePropertyChanged(nameof(IsChecked));
                    if (AppSettings.EnableDebugLog)
                      Debug.WriteLine($"✅ IsChecked changed for '{Label}' to {value}");
                }
            }
        }

        public int Count
        {
            get => _count;
            set
            {
                if (_count != value)
                {
                    _count = value;
                    RaisePropertyChanged(nameof(Count));
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void RaisePropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

}
