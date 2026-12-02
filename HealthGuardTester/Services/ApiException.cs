using System.Text.Json;
using HealthGuardTester.Models;

namespace HealthGuardTester.Services;

/// <summary>화면에 그대로 보여줄 수 있는 메시지를 담는 API 호출 오류</summary>
public sealed class ApiException : Exception
{
    public ApiException(string message, Exception? innerException = null, int? statusCode = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    /// <summary>서버가 오류를 응답한 경우의 HTTP 상태 코드. 연결 실패·시간 초과는 null.</summary>
    public int? StatusCode { get; }

    /// <summary>서버의 오류 응답 본문으로 예외를 만든다.</summary>
    public static ApiException FromResponse(int statusCode, string body)
    {
        string? message = null;

        try
        {
            message = JsonSerializer.Deserialize<ApiError>(body, ApiJson.Options)?.Message;
        }
        catch (JsonException)
        {
            // JSON 이 아닌 오류 응답은 상태 코드만 표시한다.
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            message = "서버 요청이 실패했습니다.";
        }

        return new ApiException($"[HTTP {statusCode}] {message}", statusCode: statusCode);
    }
}
