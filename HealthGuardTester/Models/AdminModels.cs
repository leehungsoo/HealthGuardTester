namespace HealthGuardTester.Models;

// 서버의 AdminDtos 와 같은 구조 (JSON 은 camelCase 로 자동 매핑)

/// <summary>POST /api/admin/login 요청 본문</summary>
public sealed record LoginRequest(string Id, string Pwd);

/// <summary>POST /api/admin/login 응답. Result 는 "ok" 또는 "none"</summary>
public sealed record LoginResponse(string? Result, AdminInfo? Admin);

public sealed record AdminInfo(
    long Id,
    string? LoginId,
    string? Name,
    string? Department,
    string? Position,
    string? Phone,
    int? Status,
    string? CreatedAt,
    bool FirebaseLinked,
    string? PermissionCode,
    string? Permission);

/// <summary>서버 오류 응답 (ApiErrorResponse)</summary>
public sealed record ApiError(int Status, string? Error, string? Message, string? Path);
