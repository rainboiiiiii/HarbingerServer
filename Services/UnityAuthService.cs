using System.Net.Http.Headers;
using System.Text;
using GameBackend.Api.Data;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;

namespace GameBackend.Api.Services;

public class UnityAuthService
{
    private readonly HttpClient _httpClient;
    private readonly UnityAuthOptions _options;
    private readonly ILogger<UnityAuthService> _logger;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _cachedToken;
    private DateTime _expiresAtUtc;

    public UnityAuthService(HttpClient httpClient, IOptions<UnityAuthOptions> options, ILogger<UnityAuthService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string> GetAccessTokenAsync()
    {
        if (!string.IsNullOrEmpty(_cachedToken) && DateTime.UtcNow < _expiresAtUtc)
        {
            return _cachedToken;
        }

        await _tokenLock.WaitAsync();
        try
        {
            if (!string.IsNullOrEmpty(_cachedToken) && DateTime.UtcNow < _expiresAtUtc)
            {
                return _cachedToken;
            }

            if (string.IsNullOrWhiteSpace(_options.KeyId) || string.IsNullOrWhiteSpace(_options.SecretKey))
            {
                throw new InvalidOperationException("UnityAuth KeyId and SecretKey are not configured.");
            }

            var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.KeyId}:{_options.SecretKey}"));
            var requestUri = _options.TokenExchangeUrl;
            if (!string.IsNullOrWhiteSpace(_options.ProjectId))
            {
                var separator = requestUri.Contains('?') ? "&" : "?";
                requestUri = $"{requestUri}{separator}projectId={Uri.EscapeDataString(_options.ProjectId)}";
                if (!string.IsNullOrWhiteSpace(_options.EnvironmentId))
                {
                    requestUri = $"{requestUri}&environmentId={Uri.EscapeDataString(_options.EnvironmentId)}";
                }
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, requestUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

            var response = await _httpClient.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Unity token exchange failed: {Status} {Body}", (int)response.StatusCode, body);
                throw new HttpRequestException($"Unity token exchange failed: {(int)response.StatusCode} {body}");
            }

            var token = JsonConvert.DeserializeObject<UnityTokenResponse>(body);
            if (string.IsNullOrWhiteSpace(token?.AccessToken))
            {
                throw new InvalidOperationException("Unity token exchange returned no access token.");
            }

            _cachedToken = token.AccessToken;
            _expiresAtUtc = DateTime.UtcNow.AddMinutes(50);
            return _cachedToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private sealed class UnityTokenResponse
    {
        [JsonProperty("accessToken")]
        public string? AccessToken { get; set; }
    }
}
