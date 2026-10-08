using System.Globalization;
using System.Net.Http.Json;

namespace WildTracker.Integration.Tests.API.Clients;

public abstract class ApiClientBase(HttpClient http)
{
    protected HttpClient Http { get; } = http;

    protected async Task<ApiResponse<T>> GetAsync<T>(string url) =>
        await ApiResponse<T>.FromAsync(await Http.GetAsync(url));

    protected async Task<ApiResponse<T>> PostAsync<T>(string url, object body) =>
        await ApiResponse<T>.FromAsync(await Http.PostAsJsonAsync(url, body, JsonDefaults.Options));

    protected async Task<ApiResponse<T>> PostAsync<T>(string url) =>
        await ApiResponse<T>.FromAsync(await Http.PostAsync(url, content: null));

    protected async Task<ApiResponse<T>> PutAsync<T>(string url, object body) =>
        await ApiResponse<T>.FromAsync(await Http.PutAsJsonAsync(url, body, JsonDefaults.Options));

    protected async Task<ApiResponse> DeleteAsync(string url) =>
        await ApiResponse.FromAsync(await Http.DeleteAsync(url));

    /// <summary>Builds "path?a=1&amp;b=2", skipping null values. Dates go out as ISO 8601.</summary>
    protected static string WithQuery(string path, params (string Key, object? Value)[] parameters)
    {
        var pairs = parameters
            .Where(p => p.Value is not null)
            .Select(p => $"{p.Key}={Uri.EscapeDataString(Format(p.Value!))}")
            .ToList();

        return pairs.Count == 0 ? path : $"{path}?{string.Join('&', pairs)}";
    }

    private static string Format(object value) => value switch
    {
        DateTime d => d.ToString("O", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()!,
    };
}
