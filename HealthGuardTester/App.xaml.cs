using System.Windows;
using System.Windows.Threading;
using HealthGuardTester.Services;
using HealthGuardTester.ViewModels;

namespace HealthGuardTester;

public partial class App : Application
{
    private ApiClient? _apiClient;

    protected override void OnStartup(StartupEventArgs e)
    {
        RegisterErrorHandlers();
        base.OnStartup(e);

        var settings = AppSettings.Load();
        ErrorLog.SetDirectory(settings.LogDirectory);
        _apiClient = new ApiClient(TimeSpan.FromSeconds(settings.TimeoutSeconds));

        var window = new MainWindow
        {
            DataContext = new MainViewModel(_apiClient, settings)
        };
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _apiClient?.Dispose();
        base.OnExit(e);
    }

    /// <summary>처리하지 못한 예외도 로그 파일에 남긴다.</summary>
    private void RegisterErrorHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            ErrorLog.Write("치명적 오류", "처리하지 못한 예외로 종료합니다.", args.ExceptionObject as Exception);

        TaskScheduler.UnobservedTaskException += (_, args) =>
            ErrorLog.Write("백그라운드 작업", args.Exception.Message, args.Exception);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ErrorLog.Write("화면", e.Exception.Message, e.Exception);

        // 시작 중의 오류는 창이 없는 채로 남지 않도록 그대로 종료한다.
        if (MainWindow is not { IsLoaded: true }) return;

        MessageBox.Show(
            $"오류가 발생했습니다. 자세한 내용은 로그 파일을 확인해 주세요.\n\n{e.Exception.Message}",
            "헬스가드 테스트 프로그램",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        e.Handled = true;
    }
}
