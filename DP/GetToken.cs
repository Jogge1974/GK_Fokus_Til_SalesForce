using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace MigrateFokusToSF
{

    public class OAuthTokenService
    {

        private readonly OAuthConfig _config;
        private readonly HttpClient _httpClient;

        public OAuthTokenService(OAuthConfig config)
        {
            _config = config;
            _httpClient = new HttpClient();
        }

        public async Task<string> GetTokenAsync()
        {

            try
            {
                string credentials = $"{_config.ClientId}:{_config.ClientSecret}";

                string headerValue = Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials));

                _httpClient.DefaultRequestHeaders.Clear();
                _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {headerValue}");
                _httpClient.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", _config.OcpSubscriptionKey);
                _httpClient.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                _httpClient.DefaultRequestHeaders.Add("api-version", "1");

                var content = new FormUrlEncodedContent(new Dictionary<string, string>() { { "client_id", _config.ClientId }, { "client_secret", _config.ClientSecret }, { "scope", _config.Scope }, { "grant_type", "client_credentials" } });

                var response = await _httpClient.PostAsync(_config.TokenUrl, content);
                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync();

                return JsonDocument.Parse(json).RootElement.GetProperty("access_token").GetString();
            }

            catch (Exception ex)
            {
                dpUtil.WriteLog(ex);
                return "[|failed|]";
            }

        }

    }
}