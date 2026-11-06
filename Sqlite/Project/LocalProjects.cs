using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Runtime.Intrinsics.Arm;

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

            string sql = $"SELECT TOP (1) sf_projectId FROM tbl_sf_projects WHERE projectId = '{projectId}';";

            using (var cmd = new SqlCommand(sql, conn))
            {
                var result = cmd.ExecuteScalar();

                if (result is not null && !ReferenceEquals(result, DBNull.Value))
                {
                    return result.ToString();
                }
            }

            return null;

        }

        public static List<ProjectWithWorkOrders> GetSfProjectsByDep(SqlConnection conn, string dep, string specielleProsjekt)
        {
            string filterProsjekt = string.IsNullOrWhiteSpace(specielleProsjekt) ? "" : $" AND projectId IN ({specielleProsjekt})";


            var results = new List<ProjectWithWorkOrders>();

            if (string.IsNullOrWhiteSpace(dep))
            {
                return results;
            }

            string sql = @"SELECT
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
WHERE costCentreId = @dep" + filterProsjekt;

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
        public static List<ProjectWithWorkOrders> GetSfProjectsAndWorkordersByDep(SqlConnection conn, string dep, string specielleProsjekt)
        {

            var results = new List<ProjectWithWorkOrders>();

            if (string.IsNullOrWhiteSpace(dep))
            {
                return results;
            }

            string filterProsjekt = string.IsNullOrWhiteSpace(specielleProsjekt) ? "" : $" AND projectId IN ({specielleProsjekt})";

            string sql = $"SELECT * FROM tbl_sf_projects WHERE costCentreId = '{dep}'{filterProsjekt}";

            using (var cmd = new SqlCommand(sql, conn))
            {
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
                            sfNr = DbString(reader, "sfNr"),
                            WorkOrders = new List<WorkOrderData>()
                        };

                        results.Add(p);

                    }

                }
            }

            foreach (var project in results)
            {
                project.WorkOrders = GetSfWorkOrdersByProjectId(conn, project.ProjectId);
            }

            return results;

        }

        private static List<WorkOrderData> GetSfWorkOrdersByProjectId(SqlConnection conn, string projectId)
        {
            var results = new List<WorkOrderData>();

            if (string.IsNullOrWhiteSpace(projectId))
            {
                return results;
            }

            string sql = $"SELECT * FROM tbl_sf_workorders WHERE projectId = '{projectId}'";

            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {

                        var p = new WorkOrderData()
                        {
                            Id = DbString(reader, "id"),
                            ProjectId = DbString(reader, "projectId"),
                            SfWorkOrderId = DbString(reader, "sf_workorderId"),
                            Building = DbString(reader, "building"),
                            Category1 = DbString(reader, "category1"),
                            CompanyId = DbString(reader, "companyId"),
                            Contactpoints = DbString(reader, "contactpoints"),
                            CreatedAtUtc = DbString(reader, "createdAtUtc"),
                            CreatedBy = DbString(reader, "createdBy"),
                            CustomerInformation = DbString(reader, "customerInformation"),
                            Dates = DbString(reader, "dates"),
                            ETag = DbString(reader, "eTag"),
                            ProductType = DbString(reader, "productType"),
                            ProjectManagerId = DbString(reader, "projectManagerId"),
                            ProjectType = DbString(reader, "projectType"),
                            SalesforceStatus = DbString(reader, "salesforceStatus"),
                            Status = DbString(reader, "status"),
                            Sva = DbString(reader, "sva"),
                            TimesheetCompletionDate = DbString(reader, "timesheetCompletionDate"),
                            UpdatedAtUtc = DbString(reader, "updatedAtUtc"),
                            UpdatedBy = DbString(reader, "updatedBy"),
                            WorkorderId = DbString(reader, "workorderId"),
                            WorkorderName = DbString(reader, "workorderName"),
                            RowHash = DbString(reader, "row_hash"),
                            CustomerId = DbString(reader, "customerId"),
                            ErrorMsg = DbString(reader, "errorMsg")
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