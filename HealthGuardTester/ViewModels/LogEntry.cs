namespace HealthGuardTester.ViewModels;

// 같은 내용의 로그도 서로 다른 항목이어야 하므로 record 가 아닌 class 를 사용한다.
public sealed class LogEntry
{
    public LogEntry(string message, bool isError)
    {
        Text = $"{DateTime.Now:HH:mm:ss}  {message}";
        IsError = isError;
    }

    public string Text { get; }

    public bool IsError { get; }
}
