using HealthGuardTester.Models;
using HealthGuardTester.Services;

namespace HealthGuardTester.ViewModels;

/// <summary>화면 전환 담당</summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly ApiClient _apiClient;
    private readonly AppSettings _settings;
    private ViewModelBase _currentViewModel;

    public MainViewModel(ApiClient apiClient, AppSettings settings)
    {
        _apiClient = apiClient;
        _settings = settings;
        _currentViewModel = CreateLogin(settings.ServerUrl, string.Empty);
    }

    public ViewModelBase CurrentViewModel
    {
        get => _currentViewModel;
        private set => SetProperty(ref _currentViewModel, value);
    }

    private LoginViewModel CreateLogin(string serverUrl, string loginId) =>
        new(_apiClient, serverUrl, loginId, ShowHome);

    private void ShowHome(AdminInfo admin, Uri serverUrl, LoginRequest credentials)
    {
        var workerList = new WorkerListViewModel(_apiClient, serverUrl, credentials, _settings);

        CurrentViewModel = new HomeViewModel(
            admin,
            serverUrl,
            workerList,
            logout: () => CurrentViewModel = CreateLogin(serverUrl.ToString(), admin.LoginId ?? string.Empty));

        // 화면 전환 직후 근로자 목록을 가져온다. 오류는 LoadAsync 안에서 로그로 표시한다.
        _ = workerList.LoadAsync();
    }
}
