using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace MigrateFokusToSF
{

    static class LocalProjects
    {
        public static string GetSfProjectId(SqlConnection conn, string projectId)
        {

            if (string.IsNullOrWhiteSpace(projectId))
            {
                return null;
            }

            string sql = @"SELECT TOP (1) sf_projectId
         FROM tbl_sf_projects
         WHERE projectId = @projectId;";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@projectId", projectId);

                var result = cmd.ExecuteScalar();

                if (result is not null && !ReferenceEquals(result, DBNull.Value))
                {
                    return result.ToString();
                }
            }

            return null;

        }

        public static List<ProjectWithWorkOrders> GetSfProjectsByDep(SqlConnection conn, string dep, string proArr)
        {

            var results = new List<ProjectWithWorkOrders>();

            if (string.IsNullOrWhiteSpace(dep))
            {
                return results;
            }

            string sql = "";
            if (proArr is null)
            {
                sql = @"SELECT
    projectId,
    sf_projectId,
    name,
    type,
    parentProjectId,
    costCentreId,
    category1Id,
    productType,
    companyId,
    projectManagerEmployeeNr,
    sellerId,
    projectDuration_createdAt,
    dateFrom,
    dateTo,
    completedDate,
    customerInfoId,
    customerReference,
    status,
    buildingId,
    errorMsg,
    dpid,sfnr
FROM tbl_sf_projects
WHERE costCentreId = @dep";
            }

            else
            {
                sql = @"SELECT
    projectId,
    sf_projectId,
    name,
    type,
    parentProjectId,
    costCentreId,
    category1Id,
    productType,
    companyId,
    projectManagerEmployeeNr,
    sellerId,
    projectDuration_createdAt,
    dateFrom,
    dateTo,
    completedDate,
    customerInfoId,
    customerReference,
    status,
    buildingId,
    errorMsg,
    dpid,sfnr
FROM tbl_sf_projects
WHERE projectId in (" + proArr + ")";
                // dep = proArr
            }

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@dep", dep);

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        var p = new ProjectWithWorkOrders()
                        {
                            ProjectId = DbString(reader, "projectId"),
                            SfProjectId = DbString(reader, "sf_projectId"),
                            Name = DbString(reader, "name"),
                            Type = DbString(reader, "type"),
                            ParentProjectId = DbString(reader, "parentProjectId"),
                            CostCentreId = DbString(reader, "costCentreId"),
                            Category1Id = DbString(reader, "category1Id"),
                            ProductType = DbString(reader, "productType"),
                            CompanyId = DbString(reader, "companyId"),
                            ProjectManagerEmployeeNr = DbString(reader, "projectManagerEmployeeNr"),
                            SellerId = DbString(reader, "sellerId"),
                            ProjectDurationCreatedAt = DbString(reader, "projectDuration_createdAt"),
                            DateFrom = DbString(reader, "dateFrom"),
                            DateTo = DbString(reader, "dateTo"),
                            CompletedDate = DbString(reader, "completedDate"),
                            CustomerInfoId = DbString(reader, "customerInfoId"),
                            CustomerReference = DbString(reader, "customerReference"),
                            Status = DbString(reader, "status"),
                            BuildingId = DbString(reader, "buildingId"),
                            ErrorMsg = DbString(reader, "errorMsg"),
                            dpID = DbString(reader, "dpId"),
                            sfNr = DbString(reader, "sfNr")
                        };

                        results.Add(p);

                    }

                }
            }

            return results;

        }
        private static string DbString(IDataRecord reader, string columnName)
        {

            int ordinal = reader.GetOrdinal(columnName);

            if (reader.IsDBNull(ordinal))
            {
                return null;
            }

            return reader.GetValue(ordinal).ToString();

        }




    }
}