using HealthGuardTester.Models;
using HealthGuardTester.Services;

namespace HealthGuardTester.ViewModels;

public sealed class LoginViewModel : ViewModelBase
{
    private readonly ApiClient _apiClient;
    private readonly Action<AdminInfo, Uri, LoginRequest> _loginSucceeded;

    private string _serverUrl;
    private string _loginId;
    private string _password = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isBusy;

    public LoginViewModel(
        ApiClient apiClient,
        string serverUrl,
        string loginId,
        Action<AdminInfo, Uri, LoginRequest> loginSucceeded)
    {
        _apiClient = apiClient;
        _serverUrl = serverUrl;
        _loginId = loginId;
        _loginSucceeded = loginSucceeded;

        LoginCommand = new AsyncRelayCommand(LoginAsync, CanLogin);
    }

    public string ServerUrl
    {
        get => _serverUrl;
        set => SetProperty(ref _serverUrl, value);
    }

    public string LoginId
    {
        get => _loginId;
        set => SetProperty(ref _loginId, value);
    }

    /// <summary>PasswordBox 는 바인딩을 지원하지 않아 LoginView 에서 값을 전달한다.</summary>
    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsIdle));
            }
        }
    }

    /// <summary>입력란 활성화 여부</summary>
    public bool IsIdle => !IsBusy;

    public AsyncRelayCommand LoginCommand { get; }

    private bool CanLogin() =>
        !string.IsNullOrWhiteSpace(ServerUrl) &&
        !string.IsNullOrWhiteSpace(LoginId) &&
        !string.IsNullOrWhiteSpace(Password);

    private async Task LoginAsync()
    {
        ErrorMessage = string.Empty;

        if (!TryParseServerUrl(ServerUrl, out var serverUrl))
        {
            ErrorMessage = "서버 주소는 http://localhost:8080 형식으로 입력해 주세요.";
            return;
        }

        IsBusy = true;

        try
        {
            // 근로자 목록 조회에도 관리자 인증이 필요해 로그인에 성공한 계정을 전달한다.
            var credentials = new LoginRequest(LoginId.Trim(), Password);
            var admin = await _apiClient.LoginAsync(serverUrl, credentials.Id, credentials.Pwd);

            if (admin is null)
            {
                ErrorMessage = "아이디 또는 비밀번호가 올바르지 않거나 비활성 계정입니다.";
                ErrorLog.Write("관리자 로그인", $"{ErrorMessage} (아이디: {credentials.Id}, 서버: {serverUrl})");
                return;
            }

            Password = string.Empty;
            _loginSucceeded(admin, serverUrl, credentials);
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
            ErrorLog.Write("관리자 로그인", $"{ex.Message} (서버: {serverUrl})", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static bool TryParseServerUrl(string text, out Uri serverUrl)
    {
        // 끝에 '/' 가 있어야 상대 경로를 붙일 때 하위 경로가 유지된다.
        var normalized = text.Trim().TrimEnd('/') + "/";

        if (Uri.TryCreate(normalized, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            serverUrl = uri;
            return true;
        }

        serverUrl = null!;
        return false;
    }
}
