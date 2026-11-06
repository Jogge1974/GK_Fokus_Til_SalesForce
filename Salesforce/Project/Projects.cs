using System;
using System.Data;
using System.Linq;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{
    public static class ProjectdataToDataplattform
    {
        private sealed class SalesforceWorkOrder
        {
            public string WorkOrderNumber { get; set; }
            public string BuildingId { get; set; }
            public string LocationType { get; set; }
        }

        public static void Update(SqlConnection conn, string dep, string sfToken, string sfApiUrl, string sfOcpKey,
            string dpToken, string dpApiUrl, string dpOcpKey, string specielleProsjekt)
        {
            var projects = LocalProjects.GetSfProjectsByDep(conn, dep, specielleProsjekt);

            foreach (var project in projects)
            {
                if (string.IsNullOrWhiteSpace(project.ProjectId) || string.IsNullOrWhiteSpace(project.SfProjectId))
                {
                    LogHelper.WriteLine($"{project.ProjectId} - {project.Name}, missing project or WorkOrder id. No Update!");
                    continue;
                }

                try
                {
                    var workOrder = GetSalesforceWorkOrder(sfApiUrl, sfToken, sfOcpKey, project.SfProjectId);
                    if (workOrder is null)
                    {
                        LogHelper.WriteLine($"{project.ProjectId} - {project.Name}, WorkOrder not found in Salesforce. No Update!");
                        continue;
                    }

                    var dpProjects = GetProject.GetDPProjectJson(project.ProjectId, dpOcpKey, dpToken, dpApiUrl);
                    var root = dpProjects?.OfType<JObject>().FirstOrDefault();
                    if (root is null)
                    {
                        LogHelper.WriteLine($"{project.ProjectId} - {project.Name}, project not found in Dataplattformen. No Update!");
                        continue;
                    }

                    bool hasChanged = UpdateExternalSystems(root, workOrder.WorkOrderNumber);

                    //SKA INTE LÄNGRE GÖRAS - ny flyt i sync till dataplattformen tar hand om det
                    //string buildingType = MapBuildingType(workOrder.LocationType);
                    //bool has_event = UpdateBuilding(root, workOrder.BuildingId, buildingType);
                    //has_event = has_event || UpdateRelatedValues(root, buildingType);
                    //hasChanged = hasChanged || has_event;

                    if (!hasChanged)
                    {
                        LogHelper.WriteLine($"Noupdate to dP: {project.CostCentreId} - {project.ProjectId} - {project.Name}, no changes");
                        continue;
                    }

                    string utcNow = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ");
                    root["updatedBy"] = "FokusMigration_NoEvent";
                    root["updatedAtUtc"] = utcNow;
                    root["UpsertedBy"] = "FokusMigration_NoEvent";
                    root["UpsertedAtUtc"] = utcNow;

                    bool updated = GetProject.Put_ProjectAsync(root.ToString(Newtonsoft.Json.Formatting.None), dpToken, dpOcpKey, dpApiUrl);
                    LogHelper.WriteLine(updated
                        ? $"{project.CostCentreId} - {project.ProjectId} - {project.Name} updated"
                        : $"Failed to update project data in dP: {project.CostCentreId} - {project.ProjectId} - {project.Name}");
                }
                catch (Exception ex)
                {
                    LogHelper.WriteLine($"Project data update failed for {project.ProjectId}: {ex.Message}");
                }
            }
        }

        private static SalesforceWorkOrder GetSalesforceWorkOrder(string apiUrl, string token, string ocpKey, string workOrderId)
        {
            string soql = $"SELECT WorkOrderNumber, Location.ExternalID__c, Location.LocationType FROM WorkOrder WHERE Id = '{workOrderId.Replace("'", "\\'")}'";
            string url = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            using var client = new System.Net.Http.HttpClient();
            client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", token);
            client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpKey);

            var response = client.GetAsync(url).GetAwaiter().GetResult();
            response.EnsureSuccessStatusCode();
            var result = JObject.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            var record = result["records"]?.FirstOrDefault() as JObject;
            if (record is null)
                return null;

            var location = record["Location"] as JObject;
            return new SalesforceWorkOrder
            {
                WorkOrderNumber = record["WorkOrderNumber"]?.ToString(),
                BuildingId = location?["ExternalID__c"]?.ToString(),
                LocationType = location?["LocationType"]?.ToString()
            };
        }

        private static bool UpdateBuilding(JObject root, string buildingId, string buildingType)
        {
            var building = root["building"] as JObject ?? new JObject();
            bool changed = root["building"] is not JObject;

            if (!string.IsNullOrWhiteSpace(buildingId) && building["buildingId"]?.ToString() != buildingId)
            {
                building["buildingId"] = buildingId;
                changed = true;
            }

            if (!string.IsNullOrWhiteSpace(buildingType) && building["buildingType"]?.ToString() != buildingType)
            {
                building["buildingType"] = buildingType;
                changed = true;
            }

            if (changed)
                root["building"] = building;

            return changed;
        }

        public static bool UpdateExternalSystems(JObject root, string workOrderNumber)
        {
            if (string.IsNullOrWhiteSpace(workOrderNumber))
                return false;

            var systems = root["externalSystems"] as JArray ?? new JArray();
            bool changed = root["externalSystems"] is not JArray;
            var salesforce = systems.OfType<JObject>().FirstOrDefault(x =>
                string.Equals(x["system"]?.ToString(), "Salesforce", StringComparison.OrdinalIgnoreCase));

            if (salesforce is null)
            {
                systems.Add(new JObject { ["system"] = "Salesforce", ["id"] = workOrderNumber });
                changed = true;
            }
            else if (salesforce["id"]?.ToString() != workOrderNumber)
            {
                salesforce["id"] = workOrderNumber;
                changed = true;
            }

            if (changed)
                root["externalSystems"] = systems;

            return changed;
        }

        private static bool UpdateRelatedValues(JObject root, string buildingType)
        {
            if (string.IsNullOrWhiteSpace(buildingType) || root["relatedValues"] is not JArray relatedValues)
                return false;

            bool changed = false;
            foreach (var relatedValue in relatedValues.OfType<JObject>().Where(x =>
                string.Equals(x["relationId"]?.ToString(), "N21", StringComparison.OrdinalIgnoreCase)))
            {
                if (relatedValue["relatedValue"]?.ToString() != buildingType)
                {
                    relatedValue["relatedValue"] = buildingType;
                    changed = true;
                }
            }

            return changed;
        }

        private static string MapBuildingType(string input)
        {
            return input?.Trim().ToLowerInvariant() switch
            {
                "residential" => "0",
                "office" => "1",
                "commercial" => "2",
                "education" => "3",
                "health" => "4",
                "hotelrestaurant" => "5",
                "industry" => "6",
                "sportsfacility" => "7",
                "mountainfacility" => "8",
                "other" => "9",
                "unknown" => "9",
                "offshore" => "10",
                _ => ""
            };
        }
    }
}
