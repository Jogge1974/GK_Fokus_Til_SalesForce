using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;

namespace MigrateFokusToSF
{
    public class OAuthConfig
    {
        public string TenantId { get; set; }
        public string ClientId { get; set; }
        public string ClientSecret { get; set; }
        public string Scope { get; set; }
        public string TokenUrl { get; set; }
        public string OcpSubscriptionKey { get; set; }
        public string Url { get; set; }
    }

    static class SFToken
    {
        public static string GetTokenCustomer(OAuthConfig keys)
        {
            try
            {
                return dpUtil.RequestToken(keys.TokenUrl, keys.ClientId, keys.ClientSecret, keys.Scope, keys.OcpSubscriptionKey);
            }
            catch (Exception ex)
            {
                dpUtil.WriteLog(ex);
                return "[|failed|]";
            }
        }
        public static string GetTokenEmps(OAuthConfig keys)
        {
            try
            {
                return dpUtil.RequestToken(keys.TokenUrl, keys.ClientId, keys.ClientSecret, keys.Scope, keys.OcpSubscriptionKey);
            }
            catch (Exception ex)
            {
                dpUtil.WriteLog(ex);
                return "[|failed|]";
            }
        }
        public static string GetSalesforceToken(OAuthConfig p_oAuth)
        {

            string tokenUrl = "https://login.microsoftonline.com/" + p_oAuth.TenantId + "/oauth2/v2.0/token";

            using (var client = new HttpClient())
            {

                // Headers
                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                // client.DefaultRequestHeaders.Add(
                // '   "Cookie",
                // "fpc=Aof_Xy1NSY1Mu09QGCk8dFM6QGCTAQAAAKJDc98OAAAA; stsservicecookie=estsfd; x-ms-gateway-slice=estsfd")

                // Body (application/x-www-form-urlencoded)
                var postData = new Dictionary<string, string>() { { "grant_type", "client_credentials" }, { "client_secret", p_oAuth.ClientSecret }, { "client_id", p_oAuth.ClientId }, { "scope", p_oAuth.Scope } };

                var content = new FormUrlEncodedContent(postData);

                // POST request
                var response = client.PostAsync(tokenUrl, content).GetAwaiter().GetResult();

                response.EnsureSuccessStatusCode();

                // Read JSON response
                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                // Enkel parsing (uten ekstra biblioteker)
                string token = System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("access_token").GetString();

                return token;
            }

        }
    }
}