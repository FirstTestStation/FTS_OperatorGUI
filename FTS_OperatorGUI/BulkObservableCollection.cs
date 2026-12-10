using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace FTS_OperatorGUI.Models
{
    /// <summary>
    /// ObservableCollection that raises a single Reset notification for bulk operations
    /// instead of one CollectionChanged event per item.
    /// </summary>
    public class BulkObservableCollection<T> : ObservableCollection<T>
    {
        public void ReplaceAll(IEnumerable<T> items)
        {
            Items.Clear();
            foreach (var item in items)
                Items.Add(item);
            NotifyReset();
        }

        public void AddRange(IEnumerable<T> items)
        {
            foreach (var item in items)
                Items.Add(item);
            NotifyReset();
        }

        private void NotifyReset()
        {
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }
}
