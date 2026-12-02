using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using System.Windows.Threading;
using HealthGuardTester.Models;
using HealthGuardTester.Services;
using HealthGuardTester.Simulation;

namespace HealthGuardTester.ViewModels;

/// <summary>근로자 목록과 시뮬레이션 실행</summary>
public sealed class WorkerListViewModel : ViewModelBase
{
    private const int MinDelaySeconds = 1;
    private const int MaxDelaySeconds = 3600;
    private const int MaxWorkSendCount = 1000;
    private const int MaxLogCount = 2000;

    private readonly ApiClient _apiClient;
    private readonly Uri _serverUrl;
    private readonly LoginRequest _credentials;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;

    private CancellationTokenSource? _stopSource;
    private Task _runningTask = Task.CompletedTask;
    private bool _isLoading;
    private bool _isRunning;
    private string _bulkDelayText;
    private string _workSendCountText;
    private string _maxExtraDelayText;
    private readonly WalkArea _walkArea;
    private bool _endLeftoverWork = true;

    public WorkerListViewModel(
        ApiClient apiClient,
        Uri serverUrl,
        LoginRequest credentials,
        AppSettings settings)
    {
        _apiClient = apiClient;
        _serverUrl = serverUrl;
        _credentials = credentials;
        _bulkDelayText = settings.DefaultDelaySeconds.ToString();
        _workSendCountText = settings.DefaultWorkSendCount.ToString();
        _maxExtraDelayText = settings.DefaultMaxExtraDelayPercent.ToString();
        _walkArea = new WalkArea(
            settings.CenterLatitude, settings.CenterLongitude, settings.RadiusMeters);

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => IsIdle);
        ToggleAllCommand = new RelayCommand(ToggleAll, () => IsIdle && Workers.Any(w => w.IsAssigned));
        ApplyDelayCommand = new RelayCommand(ApplyDelay, () => IsIdle && Workers.Count > 0);
        StartCommand = new AsyncRelayCommand(StartAsync, () => IsIdle && Workers.Any(w => w.IsSelected));
        StopCommand = new RelayCommand(Stop, () => _stopSource is { IsCancellationRequested: false });
        OpenLogFolderCommand = new RelayCommand(OpenLogFolder);
    }

    public ObservableCollection<WorkerItemViewModel> Workers { get; } = new();

    public ObservableCollection<LogEntry> Logs { get; } = new();

    public ICommand RefreshCommand { get; }
    public ICommand ToggleAllCommand { get; }
    public ICommand ApplyDelayCommand { get; }
    public ICommand StartCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand OpenLogFolderCommand { get; }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value)) OnBusyChanged();
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value)) OnBusyChanged();
        }
    }

    /// <summary>목록과 설정을 바꿀 수 있는 상태</summary>
    public bool IsIdle => !IsRunning && !IsLoading;

    /// <summary>전체 선택 체크박스 상태. 배정된 근로자 중 일부만 선택하면 null.</summary>
    public bool? AllSelected
    {
        get
        {
            var selected = Workers.Count(w => w.IsSelected);

            if (selected == 0) return false;
            return selected == Workers.Count(w => w.IsAssigned) ? true : null;
        }
    }

    public string SelectionSummary =>
        $"전체 {Workers.Count}명 / 배정 {Workers.Count(w => w.IsAssigned)}명 / " +
        $"선택 {Workers.Count(w => w.IsSelected)}명";

    public string BulkDelayText
    {
        get => _bulkDelayText;
        set => SetProperty(ref _bulkDelayText, value);
    }

    public string WorkSendCountText
    {
        get => _workSendCountText;
        set => SetProperty(ref _workSendCountText, value);
    }

    /// <summary>딜레이에 임의로 더하는 시간의 최대 비율(%). 0 이면 더하지 않는다.</summary>
    public string MaxExtraDelayText
    {
        get => _maxExtraDelayText;
        set => SetProperty(ref _maxExtraDelayText, value);
    }

    public bool EndLeftoverWork
    {
        get => _endLeftoverWork;
        set => SetProperty(ref _endLeftoverWork, value);
    }

    /// <summary>근로자 목록을 다시 가져온다. 기존의 선택·딜레이는 유지한다.</summary>
    public async Task LoadAsync()
    {
        IsLoading = true;

        try
        {
            var workers = await _apiClient.GetWorkersAsync(_serverUrl, _credentials);
            var previous = Workers.ToDictionary(w => w.Idx);

            foreach (var item in Workers)
            {
                item.PropertyChanged -= OnWorkerPropertyChanged;
            }

            Workers.Clear();

            foreach (var worker in workers.OrderBy(w => w.Idx))
            {
                var item = previous.TryGetValue(worker.Idx, out var old)
                    ? new WorkerItemViewModel(worker, old.DelayText) { IsSelected = old.IsSelected }
                    : new WorkerItemViewModel(worker, BulkDelayText);

                item.PropertyChanged += OnWorkerPropertyChanged;
                Workers.Add(item);
            }

            var assigned = Workers.Count(w => w.IsAssigned);
            AddLog($"근로자 {Workers.Count}명을 가져왔습니다. (배정 {assigned}명)");

            if (Workers.Count > 0 && assigned == 0)
            {
                AddLog("배정 기간에 오늘이 포함된 근로자가 없어 선택할 수 없습니다.", isError: true);
            }
        }
        catch (ApiException ex)
        {
            AddLog($"근로자 목록 조회 실패: {ex.Message}", isError: true, ex);
        }
        catch (Exception ex)
        {
            AddLog($"근로자 목록 처리 오류: {ex.Message}", isError: true, ex);
        }
        finally
        {
            IsLoading = false;
            OnSelectionChanged();
        }
    }

    /// <summary>중지를 요청하고 모든 근로자의 근무 종료 처리가 끝날 때까지 기다린다.</summary>
    public Task StopAndWaitAsync()
    {
        Stop();
        return _runningTask;
    }

    private async Task StartAsync()
    {
        if (!TryParse(WorkSendCountText, ScenarioPlanner.MinWorkSendCount, MaxWorkSendCount, out var sendCount))
        {
            AddLog($"근무 중 전송 횟수는 {ScenarioPlanner.MinWorkSendCount}~{MaxWorkSendCount} 사이의 정수로 입력해 주세요.", isError: true);
            return;
        }

        if (!TryParse(MaxExtraDelayText, 0, 100, out var extraDelayPercent))
        {
            AddLog("랜덤 추가 딜레이는 0~100(%) 사이의 정수로 입력해 주세요.", isError: true);
            return;
        }

        // 설정이 하나라도 잘못되면 아무도 시작하지 않는다.
        var plans = new List<(WorkerItemViewModel Item, SimulationOptions Options)>();
        var valid = true;

        foreach (var item in Workers.Where(w => w.IsSelected && w.IsAssigned))
        {
            if (!TryParse(item.DelayText, MinDelaySeconds, MaxDelaySeconds, out var delay))
            {
                AddLog($"[{item.Name}] 딜레이는 {MinDelaySeconds}~{MaxDelaySeconds}초의 정수로 입력해 주세요.", isError: true);
                valid = false;
            }
            else if (string.IsNullOrWhiteSpace(item.LoginId) || string.IsNullOrWhiteSpace(item.Password))
            {
                AddLog($"[{item.Name}] 계정에 아이디 또는 비밀번호가 없습니다.", isError: true);
                valid = false;
            }
            else
            {
                plans.Add((item, new SimulationOptions(
                    item.Idx,
                    item.LoginId,
                    item.Password,
                    TimeSpan.FromSeconds(delay),
                    sendCount,
                    EndLeftoverWork,
                    extraDelayPercent,
                    _walkArea)));
            }
        }

        if (!valid || plans.Count == 0) return;

        foreach (var item in Workers)
        {
            item.Status = "대기";
            item.Progress = string.Empty;
            item.Position = string.Empty;
        }

        using var stopSource = new CancellationTokenSource();
        _stopSource = stopSource;
        IsRunning = true;

        try
        {
            var api = _apiClient.CreateMobileClient(_serverUrl);
            AddLog($"시뮬레이션 시작: {plans.Count}명 (근로자별 전용 스레드)");

            var tasks = plans
                .Select(plan => new WorkerSimulator(
                        api,
                        plan.Options,
                        update => _dispatcher.InvokeAsync(() => ApplyUpdate(plan.Item, update)))
                    .Start(stopSource.Token))
                .ToList();

            var allTasks = Task.WhenAll(tasks);
            _runningTask = allTasks;
            var outcomes = await allTasks;

            AddLog(
                $"시뮬레이션 종료: 완료 {outcomes.Count(o => o == SimulationOutcome.Completed)}명, " +
                $"중지 {outcomes.Count(o => o == SimulationOutcome.Stopped)}명, " +
                $"실패 {outcomes.Count(o => o == SimulationOutcome.Failed)}명");
        }
        catch (Exception ex)
        {
            stopSource.Cancel();
            AddLog($"시뮬레이션 오류: {ex.Message}", isError: true, ex);
        }
        finally
        {
            _stopSource = null;
            IsRunning = false;
        }
    }

    private void Stop()
    {
        if (_stopSource is not { IsCancellationRequested: false } source) return;

        AddLog("중지 요청: 진행 중인 근무를 종료하고 로그아웃합니다.");
        source.Cancel();
        CommandManager.InvalidateRequerySuggested();
    }

    private void ApplyUpdate(WorkerItemViewModel item, SimulationUpdate update)
    {
        item.Status = update.Status;
        item.Progress = update.TotalSteps > 0 ? $"{update.DoneSteps}/{update.TotalSteps}" : string.Empty;

        if (update.Position is { } position)
        {
            item.Position = $"{position.Latitude:F5}, {position.Longitude:F5}";
        }

        if (update.Message.Length > 0)
        {
            AddLog($"[{item.Name}({item.LoginId})] {update.Message}", update.IsError, update.Error);
        }
    }

    private void ToggleAll()
    {
        var select = AllSelected != true;

        foreach (var item in Workers)
        {
            item.IsSelected = select;
        }

        OnSelectionChanged();
    }

    private void ApplyDelay()
    {
        if (!TryParse(BulkDelayText, MinDelaySeconds, MaxDelaySeconds, out var delay))
        {
            AddLog($"딜레이는 {MinDelaySeconds}~{MaxDelaySeconds}초의 정수로 입력해 주세요.", isError: true);
            return;
        }

        foreach (var item in Workers)
        {
            item.DelayText = delay.ToString();
        }

        AddLog($"전체 근로자의 딜레이를 {delay}초로 설정했습니다.");
    }

    private void OnWorkerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkerItemViewModel.IsSelected)) OnSelectionChanged();
    }

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(AllSelected));
        OnPropertyChanged(nameof(SelectionSummary));
        CommandManager.InvalidateRequerySuggested();
    }

    private void OnBusyChanged()
    {
        OnPropertyChanged(nameof(IsIdle));
        CommandManager.InvalidateRequerySuggested();
    }

    private void OpenLogFolder()
    {
        try
        {
            ErrorLog.OpenDirectory();
        }
        catch (Exception ex)
        {
            AddLog($"로그 폴더를 열 수 없습니다: {ex.Message}", isError: true, ex);
        }
    }

    /// <summary>화면 로그에 추가한다. 에러는 로그 파일에도 저장한다.</summary>
    private void AddLog(string message, bool isError = false, Exception? exception = null)
    {
        Logs.Add(new LogEntry(message, isError));

        if (isError) ErrorLog.Write("근로자", message, exception);

        while (Logs.Count > MaxLogCount)
        {
            Logs.RemoveAt(0);
        }
    }

    private static bool TryParse(string text, int min, int max, out int value) =>
        int.TryParse(text, out value) && value >= min && value <= max;
}
