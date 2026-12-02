using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using HealthGuardTester.Models;

namespace HealthGuardTester.Services;

/// <summary>관리자 화면에서 사용하는 API 호출. HttpClient 하나를 프로그램 전체에서 공유한다.</summary>
public sealed class ApiClient : IDisposable
{
    private readonly HttpClient _http;

    public ApiClient(TimeSpan timeout)
    {
        _http = new HttpClient { Timeout = timeout };
    }

    /// <summary>근로자 시뮬레이션용 모바일 API 클라이언트</summary>
    public MobileApiClient CreateMobileClient(Uri serverUrl) => new(_http, serverUrl);

    /// <summary>관리자 로그인. 계정 정보가 맞지 않거나 비활성 계정이면 null.</summary>
    public async Task<AdminInfo?> LoginAsync(Uri serverUrl, string id, string password)
    {
        var url = new Uri(serverUrl, "api/admin/login");

        var body = await RequestAsync<LoginResponse>(
            () => _http.PostAsJsonAsync(url, new LoginRequest(id, password)));

        return body switch
        {
            { Result: "ok", Admin: not null } => body.Admin,
            { Result: "none" } => null,
            _ => throw new ApiException("서버의 로그인 응답 형식이 예상과 다릅니다.")
        };
    }

    /// <summary>근로자 전체 정보. 서버의 테스트 전용 API 이며 관리자 계정이 필요하다.</summary>
    public async Task<List<TestWorker>> GetWorkersAsync(Uri serverUrl, LoginRequest admin)
    {
        var url = new Uri(serverUrl, "api/test/workers");

        try
        {
            return await RequestAsync<List<TestWorker>>(() => _http.PostAsJsonAsync(url, admin));
        }
        catch (ApiException ex) when (ex.StatusCode is 404 or 405)
        {
            throw new ApiException(
                "서버에 근로자 조회 API(/api/test/workers)가 없습니다. " +
                "서버에 파일을 추가하고 test-tools 프로필로 실행했는지 확인해 주세요.",
                ex,
                ex.StatusCode);
        }
    }

    private static async Task<T> RequestAsync<T>(Func<Task<HttpResponseMessage>> send)
        where T : class
    {
        try
        {
            using var response = await send();

            if (!response.IsSuccessStatusCode)
            {
                throw ApiException.FromResponse(
                    (int)response.StatusCode, await response.Content.ReadAsStringAsync());
            }

            return await response.Content.ReadFromJsonAsync<T>(ApiJson.Options)
                   ?? throw new ApiException("서버 응답이 비어 있습니다.");
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException($"서버에 연결할 수 없습니다. 서버 주소와 실행 상태를 확인해 주세요.\n({ex.Message})", ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new ApiException("서버 응답 시간이 초과되었습니다.", ex);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            throw new ApiException("서버 응답을 해석할 수 없습니다. 서버 주소가 API 서버인지 확인해 주세요.", ex);
        }
    }

    public void Dispose() => _http.Dispose();
}
