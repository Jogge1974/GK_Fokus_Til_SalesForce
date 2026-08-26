using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace MigrateFokusToSF
{

    public class SfContactLocationResult
    {
        public string Action { get; set; }
        public string Id { get; set; }
        public string ContactId { get; set; }
        public string LocationId { get; set; }
        public Dictionary<string, object> FieldsSet { get; set; }
        public string RawCompositeResponse { get; set; }
        public string Note { get; set; }
    }

    public class SalesforceContactLocationService
    {

        public static async Task<SfContactLocationResult> UpsertSfContactLocationCompositeAsync(string accessToken, string contactId, string locationId, string apiurl, string ocpkey, string role = null, string businessSegment = null, string contactType = null, string apiVersion = "v62.0", bool failIfMultiple = false)
        {

            string compositeUrl = $"{apiurl}/salesforce/v1/composite";

            using (var httpClient = new HttpClient())
            {

                httpClient.DefaultRequestHeaders.Clear();
                httpClient.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                // 1️⃣ Build field body (kun satte felter)
                var fieldBody = new Dictionary<string, object>();

                if (role is not null)
                {
                    fieldBody["Role__c"] = role;
                }

                if (businessSegment is not null)
                {
                    fieldBody["BusinessSegment__c"] = businessSegment;
                }

                if (contactType is not null)
                {
                    // fieldBody("ContactType__c") = contactType
                }

                // 2️⃣ Lookup existing junction
                string soql = $"SELECT Id, Contact__c, Location__c FROM ContactLocation__c " + $"WHERE Contact__c = '{contactId}' AND Location__c = '{locationId}' AND Role__c = '{role}'  LIMIT 2";

                string q = Uri.EscapeDataString(soql);

                var lookupPayloadObj = new
                {
                    allOrNone = true,
                    compositeRequest = new[] {
                    new
                        {
                        @method = "GET",
                        referenceId = "cl",
                        url = $"/services/data/{apiVersion}/query/?q={q}"
                    }
                }
                };

                string lookupPayload = JsonSerializer.Serialize(lookupPayloadObj);

                var lookupResp = await httpClient.PostAsync(compositeUrl, new StringContent(lookupPayload, Encoding.UTF8, "application/json"));

                lookupResp.EnsureSuccessStatusCode();

                string lookupJson = await lookupResp.Content.ReadAsStringAsync();
                var lookupDoc = JsonDocument.Parse(lookupJson);

                var clBody = lookupDoc.RootElement.GetProperty("compositeResponse")[0].GetProperty("body");

                int totalSize = clBody.GetProperty("totalSize").GetInt32();

                if (totalSize > 1 && failIfMultiple)
                {
                    throw new Exception($"Fant flere ContactLocation__c for Contact__c={contactId} og Location__c={locationId}");
                }

                var result = new SfContactLocationResult()
                {
                    ContactId = contactId,
                    LocationId = locationId,
                    FieldsSet = fieldBody
                };

                // 3️⃣ PATCH hvis finnes
                if (totalSize >= 1)
                {

                    string id = clBody.GetProperty("records")[0].GetProperty("Id").GetString();

                    if (fieldBody.Count == 0)
                    {
                        result.Action = "NOOP";
                        result.Id = id;
                        result.Note = "Ingen felt angitt for oppdatering.";
                        return result;
                    }

                    var patchPayloadObj = new
                    {
                        allOrNone = true,
                        compositeRequest = new[] {
                        new
                            {
                            @method = "PATCH",
                            referenceId = "patchCL",
                            url = $"/services/data/{apiVersion}/sobjects/ContactLocation__c/{id}",
                            body = fieldBody
                        }
                    }
                    };

                    string patchPayload = JsonSerializer.Serialize(patchPayloadObj);

                    var patchResp = await httpClient.PostAsync(compositeUrl, new StringContent(patchPayload, Encoding.UTF8, "application/json"));

                    patchResp.EnsureSuccessStatusCode();

                    result.Action = "PATCH(composite)";
                    result.Id = id;
                    result.RawCompositeResponse = await patchResp.Content.ReadAsStringAsync();

                    return result;
                }

                // 4️⃣ POST hvis ikke finnes
                var createBody = new Dictionary<string, object>() { { "Contact__c", contactId }, { "Location__c", locationId } };

                foreach (var kv in fieldBody)
                    createBody[kv.Key] = kv.Value;

                var postPayloadObj = new
                {
                    allOrNone = true,
                    compositeRequest = new[] {
                    new
                        {
                        @method = "POST",
                        referenceId = "createCL",
                        url = $"/services/data/{apiVersion}/sobjects/ContactLocation__c",
                        body = createBody
                    }
                }
                };

                string postPayload = JsonSerializer.Serialize(postPayloadObj);

                var postResp = await httpClient.PostAsync(compositeUrl, new StringContent(postPayload, Encoding.UTF8, "application/json"));

                postResp.EnsureSuccessStatusCode();

                // Dim postJson = Await postResp.Content.ReadAsStringAsync()
                // Dim postDoc = JsonDocument.Parse(postJson)



                // Dim newId As String =
                // postDoc.RootElement.
                // GetProperty("compositeResponse")(0).
                // GetProperty("body").
                // GetProperty("id").
                // GetString()

                // result.Action = "POST(composite)"
                // result.Id = newId
                // result.RawCompositeResponse = postJson
                string postJson = await postResp.Content.ReadAsStringAsync();
                var postDoc = JsonDocument.Parse(postJson);

                string newId = null;
                string errorMsg = null;

                JsonElement responses;

                if (postDoc.RootElement.TryGetProperty("compositeResponse", out responses) && responses.GetArrayLength() > 0)
                {

                    var first = responses[0];

                    // --- status code ---
                    JsonElement statusElem;
                    int statusCode = 0;

                    if (first.TryGetProperty("httpStatusCode", out statusElem))
                    {
                        statusCode = statusElem.GetInt32();
                    }

                    // --- body ---
                    JsonElement body;

                    if (first.TryGetProperty("body", out body))
                    {

                        if (statusCode >= 200 && statusCode < 300)
                        {

                            JsonElement idElem;
                            if (body.TryGetProperty("id", out idElem))
                            {
                                newId = idElem.GetString();
                            }
                        }


                        else if (body.ValueKind == JsonValueKind.Array && body.GetArrayLength() > 0)
                        {

                            var err = body[0];

                            JsonElement msgElem;
                            JsonElement codeElem;

                            string msg = null;
                            string code = null;

                            if (err.TryGetProperty("message", out msgElem))
                            {
                                msg = msgElem.GetString();
                            }

                            if (err.TryGetProperty("errorCode", out codeElem))
                            {
                                code = codeElem.GetString();
                            }

                            errorMsg = $"{code}: {msg}";
                        }

                        else
                        {
                            errorMsg = body.ToString();

                        }

                    }

                }


                result.Action = "POST(composite)";
                result.Id = newId;
                result.RawCompositeResponse = errorMsg is not null ? errorMsg : postJson;

                return result;


            }

        }

    }
}