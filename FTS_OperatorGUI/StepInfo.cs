using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace FTS_OperatorGUI
{
    public class StepInfo : INotifyPropertyChanged
    {
        // Basic properties
        public int StepNumber { get; set; }
        public string Name { get; set; }
        public string StepType { get; set; }



        private string resultValue;
        public string ResultValue
        {
            get => resultValue;
            set
            {
                if (resultValue != value)
                {
                    resultValue = value;
                    RaisePropertyChanged();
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
                    RaisePropertyChanged();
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
                    RaisePropertyChanged();
                }
            }
        }

        // Nullable Passed property with change notification and related UI logic
        private bool? passed;
        public bool? Passed
        {
            get => passed;
            set
            {
                if (passed != value)
                {
                    passed = value;
                    RaisePropertyChanged();
                    RaisePropertyChanged(nameof(IconSymbol));
                    RaisePropertyChanged(nameof(IconColor));
                }
            }
        }

        // Icon symbol depending on Passed status and parent/child role
        public string IconSymbol
        {
            get
            {
                if (Passed == null)
                    return IsParent ? "▣" : "☐";  // parent not run: ▣, child not run: ☐
                return Passed.Value ? "✔" : "✘";
            }
        }

        // Color for the icon
        public Brush IconColor =>
            Passed == null ? Brushes.Gray : (Passed.Value ? Brushes.Green : Brushes.Red);

        // Tree structure
        public ObservableCollection<StepInfo> Children { get; set; } = new ObservableCollection<StepInfo>();

        public StepInfo Parent { get; set; } // Set this when building the tree

        // Indicates if this node has children
        public bool IsParent => Children != null && Children.Count > 0;

        // For UI indentation or level tracking (0=parent, 1=child, ...)
        public int Level { get; set; } = 0;

        // IsExpanded property for tree expand/collapse
        private bool _isExpanded;
        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded != value)
                {
                    _isExpanded = value;
                    RaisePropertyChanged();
                    RaisePropertyChanged(nameof(ExpandSymbol));
                }
            }
        }

        // Expand/collapse icon symbol
        public string ExpandSymbol => IsExpanded ? "▼" : "▶";

        // Controls visibility of connecting lines (optional, for UI details)
        public bool ShowTopLine => Parent != null && Parent.Children.IndexOf(this) > 0;
        public bool ShowBottomLine => Children != null && Children.Any();

        // Visibility for UI filtering (used in flat collections with visible/invisible rows)
        private bool _isVisible = true;
        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (_isVisible != value)
                {
                    _isVisible = value;
                    RaisePropertyChanged();
                }
            }
        }

        // INotifyPropertyChanged implementation
        public event PropertyChangedEventHandler PropertyChanged;
        protected void RaisePropertyChanged([CallerMemberName] string propertyName = null)
        {
            if (AppSettings.EnableDebugLog)
                Debug.WriteLine($"PropertyChanged: {propertyName}");
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
