using System;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json;

namespace MigrateFokusToSF
{

    static class GetOrgData
    {
        public class DpOrg
        {
            public string Id { get; set; }
            public string OrganizationStructureId { get; set; }
            public string Name { get; set; }
            public string Type { get; set; }
            public string DepartmentType { get; set; }
            public string CompanyName { get; set; }
            public string Country { get; set; }
            public string ParentId { get; set; }
            public string ParentName { get; set; }
            public string ParentType { get; set; }
            public string ParentLevel { get; set; }

            public object Manager { get; set; }
            public bool HasEmployees { get; set; }
            public string Status { get; set; }
            public string Version { get; set; }
        }


        public static DpOrg GetDpOrg(string organizationStructureId, SqlConnection SqliteConnection)
        {

            var cmd = SqliteConnection.CreateCommand();
            cmd.CommandText = @"SELECT *
FROM tbl_dP_org
WHERE organizationStructureId = @id";

            cmd.Parameters.AddWithValue("@id", organizationStructureId);

            var reader = cmd.ExecuteReader();

            try
            {
                if (reader.Read())
                {
                    var org = new DpOrg()
                    {
                        Id = ReferenceEquals(reader["id"], DBNull.Value) ? null : reader["id"].ToString(),
                        OrganizationStructureId = ReferenceEquals(reader["organizationStructureId"], DBNull.Value) ? null : reader["organizationStructureId"].ToString(),
                        Name = ReferenceEquals(reader["name"], DBNull.Value) ? null : reader["name"].ToString(),
                        Type = ReferenceEquals(reader["type"], DBNull.Value) ? null : reader["type"].ToString(),
                        DepartmentType = ReferenceEquals(reader["departmentType"], DBNull.Value) ? null : reader["departmentType"].ToString(),
                        CompanyName = ReferenceEquals(reader["companyName"], DBNull.Value) ? null : reader["companyName"].ToString(),
                        Country = ReferenceEquals(reader["country"], DBNull.Value) ? null : reader["country"].ToString(),
                        ParentId = ReferenceEquals(reader["parentId"], DBNull.Value) ? null : reader["parentId"].ToString(),
                        ParentName = ReferenceEquals(reader["parentName"], DBNull.Value) ? null : reader["parentName"].ToString(),
                        ParentType = ReferenceEquals(reader["parentType"], DBNull.Value) ? null : reader["parentType"].ToString(),
                        ParentLevel = ReferenceEquals(reader["parentLevel"], DBNull.Value) ? null : reader["parentLevel"].ToString(),
                        Status = ReferenceEquals(reader["status"], DBNull.Value) ? null : reader["status"].ToString(),
                        Version = ReferenceEquals(reader["version"], DBNull.Value) ? null : reader["version"].ToString()
                    };

                    // JSON → Object (samme som ConvertFrom-Json)
                    org.Manager = ReferenceEquals(reader["manager"], DBNull.Value) ? null : JsonConvert.DeserializeObject(reader["manager"].ToString());

                    // [bool] cast
                    org.HasEmployees = ReferenceEquals(reader["hasEmployees"], DBNull.Value) ? false : Convert.ToBoolean(reader["hasEmployees"]);

                    return org;
                }
                else
                {
                    return null;
                }
            }
            finally
            {
                reader.Close();
            }

        }

    }
}