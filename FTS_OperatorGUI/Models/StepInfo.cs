using System.CodeDom.Compiler;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace FTS_OperatorGUI
{
    public class StepInfo : INotifyPropertyChanged
    {
        // Basic properties
        public int StepNumber { get; set; }
        public string Name { get; set; } = string.Empty;
        public string StepType { get; set; } = string.Empty;
        
        private bool executed;
        public bool Executed // This tracks if the test step has been executed
        {
            get => executed;
            set
            {
                if (executed != value)
                {
                    executed = value;
                    RaisePropertyChanged();
                }
            }
        }



        private string resultValue = string.Empty;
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

        private string lowerLimit = string.Empty;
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

        private string upperLimit = string.Empty;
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

        private bool? passed;
        public bool? Passed
        {
            get => passed;
            set
            {
                if (passed != value)
                {
                    passed = value;
                    RaisePropertyChanged();              // Notify property change
                    RaisePropertyChanged(nameof(IconSymbol)); // Icon may depend on Passed
                    RaisePropertyChanged(nameof(IconColor));  // Color depends on Passed
                }
            }
        }


        private int? testStatus; // 0 = NotSet, 1 = Passed, 2 = Failed, 3 = Other (defined in StepResultListener)


        public int? TestStatus
        {
            get => testStatus;
            set
            {
                if (testStatus != value)
                {
                    testStatus = value;

                    // Update Passed based on status
                    Passed = testStatus == 1 ? true :
                             testStatus == 2 ? false : (bool?)null;

                    RaisePropertyChanged();
                    RaisePropertyChanged(nameof(IconSymbol));
                    RaisePropertyChanged(nameof(IconColor));
                }
            }
        }


        public string IconSymbol
        {
            get
            {
                // If TestStatus is null whe n the test has not been executed yet
                if (TestStatus == null)
                    return IsParent ? "▣" : "☐";  // Default symbol for NotSet or unexecuted tests (▣ for parent, ☐ for child)

                // If the test is in the "NotSet state (0), display a different symbol
                if (TestStatus == 0)
                    return "⭕";  

                // If the test is in the "Other" state (3), display a different symbol
                if (TestStatus == 3)
                    return "❔";  // A question mark or a different symbol for "Other"

                // If the test is "Passed" (1), display the "check" symbol
                if (TestStatus == 1)
                    return "✔";  // Green check for Passed

                // If the test is "Failed" (2), display the "cross" symbol
                return "✘";  // Red X for Failed
            }
        }


        // Color for the icon
        public Brush IconColor =>
            Passed == null ? Brushes.Gray : (Passed.Value ? Brushes.Green : Brushes.Red);

        // Tree structure
        public ObservableCollection<StepInfo> Children { get; set; } = new ObservableCollection<StepInfo>();

        public StepInfo? Parent { get; set; } // Set this when building the tree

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
        public bool ShowTopLine => Parent?.Children.IndexOf(this) > 0;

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
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void RaisePropertyChanged([CallerMemberName] string? propertyName = null)
        {
            if (AppSettings.EnableDebugLog)
                Debug.WriteLine($"PropertyChanged: {propertyName}");
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName ?? ""));
        }

    }
}
