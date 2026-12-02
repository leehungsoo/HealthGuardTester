namespace HealthGuardTester.Simulation;

/// <summary>근로자 한 명의 실행 설정</summary>
public sealed record SimulationOptions(
    int WorkerIdx,
    string LoginId,
    string Password,
    TimeSpan Delay,
    int WorkSendCount,
    bool EndLeftoverWork,
    int MaxExtraDelayPercent,
    WalkArea Area);

public enum SimulationOutcome
{
    Completed,
    Stopped,
    Failed
}

/// <summary>근로자 스레드가 화면에 알리는 진행 상황</summary>
public sealed record SimulationUpdate(
    string Status,
    string Message,
    int DoneSteps,
    int TotalSteps,
    bool IsError = false,
    Exception? Error = null,
    GeoPoint? Position = null);
