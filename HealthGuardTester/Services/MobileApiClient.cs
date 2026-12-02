using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using HealthGuardTester.Models;

namespace HealthGuardTester.Services;

/// <summary>
/// 근로자 앱이 사용하는 /api/mobile/** 호출.
/// 근로자마다 전용 스레드에서 실행하므로 동기 방식이며, 상태를 갖지 않아 여러 스레드가 함께 써도 된다.
/// </summary>
public sealed class MobileApiClient
{
    private const string SessionHeader = "X-Mobile-Session";

    private readonly HttpClient _http;
    private readonly Uri _serverUrl;

    internal MobileApiClient(HttpClient http, Uri serverUrl)
    {
        _http = http;
        _serverUrl = serverUrl;
    }

    /// <summary>로그인 후 세션 토큰을 반환한다.</summary>
    public string Login(string id, string password)
    {
        var response = Send<MobileLoginResponse>(
            HttpMethod.Post, "api/mobile/auth/login", null, new MobileLoginRequest(id, password));

        return string.IsNullOrEmpty(response.Token)
            ? throw new ApiException("로그인 응답에 토큰이 없습니다.")
            : response.Token;
    }

    public WorkStatusResponse GetWorkStatus(string token) =>
        Send<WorkStatusResponse>(HttpMethod.Get, "api/mobile/work/status", token);

    public WorkStatusResponse SendWorkEvent(string token, string eventName) =>
        Send<WorkStatusResponse>(
            HttpMethod.Post, "api/mobile/work/events", token, new WorkEventRequest(eventName));

    public MeasurementResponse SendMeasurement(string token, MeasurementRequest measurement) =>
        Send<MeasurementResponse>(HttpMethod.Post, "api/mobile/measurements", token, measurement);

    public void Logout(string token) =>
        Send<MobileLogoutResponse>(HttpMethod.Post, "api/mobile/auth/logout", token);

    private T Send<T>(HttpMethod method, string path, string? token, object? body = null)
        where T : class
    {
        using var request = new HttpRequestMessage(method, new Uri(_serverUrl, path));

        if (token is not null)
        {
            request.Headers.Add(SessionHeader, token);
        }

        if (body is not null)
        {
            var json = JsonSerializer.Serialize(body, body.GetType(), ApiJson.Options);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        try
        {
            using var response = _http.Send(request);
            using var reader = new StreamReader(response.Content.ReadAsStream(), Encoding.UTF8);
            var text = reader.ReadToEnd();

            if (!response.IsSuccessStatusCode)
            {
                throw ApiException.FromResponse((int)response.StatusCode, text);
            }

            return JsonSerializer.Deserialize<T>(text, ApiJson.Options)
                   ?? throw new ApiException("서버 응답이 비어 있습니다.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new ApiException($"서버와 통신할 수 없습니다. ({ex.Message})", ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new ApiException("서버 응답 시간이 초과되었습니다.", ex);
        }
        catch (JsonException ex)
        {
            throw new ApiException("서버 응답을 해석할 수 없습니다.", ex);
        }
    }
}
