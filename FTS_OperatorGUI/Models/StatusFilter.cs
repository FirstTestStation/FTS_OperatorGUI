using System.ComponentModel;

namespace FTS_OperatorGUI
{
    public class StatusFilter : INotifyPropertyChanged
    {
        private int _count;
        private bool _isChecked;
        private string? _emoji;
        private string? _label;

        public string? Emoji
        {
            get => _emoji;
            set
            {
                if (_emoji != value)
                {
                    _emoji = value;
                    RaisePropertyChanged(nameof(Emoji));
                    RaisePropertyChanged(nameof(AccessibleName));
                }
            }
        }

        public string? Label
        {
            get => _label;
            set
            {
                if (_label != value)
                {
                    _label = value;
                    RaisePropertyChanged(nameof(Label));
                    RaisePropertyChanged(nameof(AccessibleName));
                    //   Debug.WriteLine($"StatusFilter: Label set to '{value}'. AccessibleName: {AccessibleName}");
                }
            }
        }

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked != value)
                {
                    _isChecked = value;
                    RaisePropertyChanged(nameof(IsChecked));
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
                    RaisePropertyChanged(nameof(AccessibleName));
                    //  Debug.WriteLine($"StatusFilter: Count set to {value}. AccessibleName: {AccessibleName}");
                }
            }
        }

        // Accessibility-safe property
        public string AccessibleName
        {
            get
            {
                var safeEmoji = string.IsNullOrWhiteSpace(Emoji) ? "" : Emoji;
                var safeLabel = string.IsNullOrWhiteSpace(Label) ? "Unnamed" : Label;
                var result = $"{safeEmoji} {safeLabel} ({Count})".Trim();
                //    Debug.WriteLine($"StatusFilter: Calculated AccessibleName: '{result}'");
                return result;
            }
        }



        public event PropertyChangedEventHandler? PropertyChanged;

        private void RaisePropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}