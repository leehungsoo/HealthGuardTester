using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HealthGuardTester.Services;
using HealthGuardTester.ViewModels;

namespace HealthGuardTester;

public partial class MainWindow : Window
{
    private const string AppName = "헬스가드 테스트 프로그램";

    private bool _stopping;

    public MainWindow()
    {
        InitializeComponent();
        SetIcon();
        Title = $"{AppName} {BuildVersionText()}";
    }

    /// <summary>"v1.0.0 (최근 배포 2026-12-02 09:57)" 형식. 배포일은 실행 파일의 수정 시각이다.</summary>
    private static string BuildVersionText()
    {
        try
        {
            var version = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            version = version?.Split('+')[0] ?? "?";

            var path = Environment.ProcessPath;
            var published = path is not null && File.Exists(path)
                ? File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm")
                : "알 수 없음";

            return $"v{version} (최근 배포 {published})";
        }
        catch (Exception ex)
        {
            ErrorLog.Write("화면", "버전 정보를 읽지 못했습니다.", ex);
            return string.Empty;
        }
    }

    /// <summary>아이콘을 불러오지 못해도 창은 열리도록 코드에서 설정한다.</summary>
    private void SetIcon()
    {
        try
        {
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/shield.ico"));
        }
        catch (Exception ex)
        {
            ErrorLog.Write("화면", "창 아이콘을 불러오지 못했습니다.", ex);
        }
    }

    /// <summary>시뮬레이션 중에 창을 닫으면 근무 종료를 전송한 뒤 닫는다.</summary>
    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);

        if (DataContext is not MainViewModel { CurrentViewModel: HomeViewModel { WorkerList: { IsRunning: true } workerList } })
        {
            return;
        }

        e.Cancel = true;

        if (_stopping) return;

        var answer = MessageBox.Show(
            this,
            "시뮬레이션이 실행 중입니다.\n근무 종료를 전송한 뒤 프로그램을 닫을까요?",
            AppName,
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes) return;

        _stopping = true;

        try
        {
            await workerList.StopAndWaitAsync();
        }
        catch (Exception ex)
        {
            // 오류를 기록하고 창은 닫는다.
            ErrorLog.Write("종료", ex.Message, ex);
        }

        // Closing 처리가 끝난 뒤에 닫아야 한다.
        await Dispatcher.Yield(DispatcherPriority.Background);
        Close();
    }
}
