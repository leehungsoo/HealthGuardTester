using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using HealthGuardTester.ViewModels;

namespace HealthGuardTester.Views;

public partial class WorkerListView : UserControl
{
    private INotifyCollectionChanged? _logs;

    public WorkerListView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        OnUnloaded(sender, e);

        if (DataContext is WorkerListViewModel viewModel)
        {
            _logs = viewModel.Logs;
            _logs.CollectionChanged += OnLogsChanged;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_logs is not null)
        {
            _logs.CollectionChanged -= OnLogsChanged;
            _logs = null;
        }
    }

    /// <summary>새 로그가 추가되면 마지막 줄을 보여준다.</summary>
    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems is { Count: > 0 } items)
        {
            var last = items[items.Count - 1]!;

            // 목록 갱신 도중에 스크롤하지 않도록 뒤로 미룬다.
            Dispatcher.InvokeAsync(() => LogList.ScrollIntoView(last));
        }
    }
}
