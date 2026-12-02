using System.Text.Json;

namespace HealthGuardTester.Services;

internal static class ApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
