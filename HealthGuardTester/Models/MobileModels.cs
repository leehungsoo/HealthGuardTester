namespace HealthGuardTester.Models;

// /api/mobile/** 요청·응답 형식 (JSON 은 camelCase 로 자동 매핑)

public sealed record MobileLoginRequest(string Id, string Password);

public sealed record MobileLoginResponse(string? Token, int UserIdx, string? Name);

public sealed record MobileLogoutResponse(bool LoggedOut);

/// <summary>Event: START, REST, RESUME, END</summary>
public sealed record WorkEventRequest(string Event);

/// <summary>근무 상태. Phase: READY, WORKING, RESTING, STOPPED</summary>
public sealed record WorkStatusResponse(string? Phase, bool? HasAllocation);

public sealed record MeasurementRequest(
    int Bpm,
    decimal SkinTemperature,
    int Spo2,
    bool FallDetected,
    string SampleId,
    DateTimeOffset MeasuredAt,
    double Latitude,
    double Longitude);

/// <summary>Status: NORMAL, NOTICE, WARNING, DANGER, EMERGENCY</summary>
public sealed record MeasurementResponse(bool Saved, int? HealthId, string? Status);
