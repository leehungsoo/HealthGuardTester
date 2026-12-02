using System.Diagnostics;
using System.IO;
using System.Text;

namespace HealthGuardTester.Services;

/// <summary>
/// 에러를 날짜별 파일(error-yyyy-MM-dd.log)에 추가한다. 여러 스레드에서 호출할 수 있다.
/// 기록에 실패해도 프로그램 동작에는 영향을 주지 않는다.
/// </summary>
public static class ErrorLog
{
    private static readonly object Sync = new();

    // 실행 폴더에 쓸 수 없을 때 사용하는 폴더
    private static readonly string FallbackDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "HealthGuardTester",
        "logs");

    private static string _directory = Path.Combine(AppContext.BaseDirectory, "logs");

    /// <summary>로그 폴더를 바꾼다. 상대 경로는 실행 폴더 기준이다.</summary>
    public static void SetDirectory(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return;

        try
        {
            var path = Path.GetFullPath(directory, AppContext.BaseDirectory);

            lock (Sync)
            {
                _directory = path;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            Write("설정", $"LogDirectory 값을 사용할 수 없습니다: {directory}", ex);
        }
    }

    /// <param name="source">에러가 난 위치 (예: 관리자 로그인, 근로자)</param>
    /// <param name="exception">있으면 종류와 호출 스택까지 기록한다.</param>
    public static void Write(string source, string message, Exception? exception = null)
    {
        var now = DateTime.Now;
        var entry = new StringBuilder()
            .AppendLine($"[{now:yyyy-MM-dd HH:mm:ss.fff}] [{source}] {message}");

        if (exception is not null)
        {
            foreach (var line in exception.ToString().Split('\n'))
            {
                entry.Append("    ").AppendLine(line.TrimEnd('\r'));
            }
        }

        var fileName = $"error-{now:yyyy-MM-dd}.log";

        lock (Sync)
        {
            if (TryAppend(_directory, fileName, entry.ToString())) return;

            if (TryAppend(FallbackDirectory, fileName, entry.ToString()))
            {
                _directory = FallbackDirectory;
            }
            else
            {
                Debug.WriteLine($"에러 로그를 저장하지 못했습니다: {message}");
            }
        }
    }

    /// <summary>탐색기로 로그 폴더를 연다.</summary>
    public static void OpenDirectory()
    {
        string path;

        lock (Sync)
        {
            path = _directory;
        }

        Directory.CreateDirectory(path);
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private static bool TryAppend(string directory, string fileName, string text)
    {
        try
        {
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, fileName), text, Encoding.UTF8);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }
}
