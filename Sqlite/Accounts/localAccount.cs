using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace MigrateFokusToSF
{
    public static class localAccount
    {

        public static List<SfAccountLocal> GetAccountsByIdPrefix(SqlConnection conn, string prefix)
        {

            var list = new List<SfAccountLocal>();

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = @"
            SELECT *
            FROM tbl_sf_accounts
            WHERE Id LIKE @prefix
        ";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@prefix", prefix + "%");

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        var acc = new SfAccountLocal()
                        {
                            Id = reader["Id"] is DBNull ? null : reader["Id"].ToString(),
                            Name = reader["Name"] is DBNull ? null : reader["Name"].ToString(),
                            CustomerID__c = reader["CustomerID__c"] is DBNull ? null : reader["CustomerID__c"].ToString(),
                            CompanyRegistrationNumber__c = reader["CompanyRegistrationNumber__c"] is DBNull ? null : reader["CompanyRegistrationNumber__c"].ToString(),
                            errormsg = reader["errormsg"] is DBNull ? null : reader["errormsg"].ToString(),
                            dp_row_id = reader["dp_row_id"] is DBNull ? null : reader["dp_row_id"].ToString(),
                            fk_row_id = reader["fk_row_id"] is DBNull ? null : reader["fk_row_id"].ToString(),
                            ExternalID__c = reader["ExternalID__c"] is DBNull ? null : reader["ExternalID__c"].ToString(),
                            costcenterno = reader["costcenterno"] is DBNull ? null : reader["costcenterno"].ToString(),
                            dpid = reader["dpid"] is DBNull ? null : reader["dpid"].ToString()
                        };

                        if (!(reader["createdt"] is DBNull))
                        {
                            acc.createdt = Convert.ToDateTime(reader["createdt"]);
                        }

                        if (!(reader["updatedt"] is DBNull))
                        {
                            acc.updatedt = Convert.ToDateTime(reader["updatedt"]);
                        }

                        list.Add(acc);

                    }

                }
            }

            return list;

        }

        public static SfAccountLocal GetAccountsByCustomerNumber(SqlConnection conn, string customerNumber)
        {

            var list = new List<SfAccountLocal>();

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            if(string.IsNullOrEmpty(customerNumber))
            {
                customerNumber = "DUMMY";
            }


            string sql = @"
            SELECT *
            FROM tbl_sf_accounts
            WHERE CustomerID__c = @customerNumber
        ";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@customerNumber", customerNumber);

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {
                        return new SfAccountLocal()
                        {
                            Id = reader["Id"] is DBNull ? null : reader["Id"].ToString(),
                            Name = reader["Name"] is DBNull ? null : reader["Name"].ToString(),
                            CustomerID__c = reader["CustomerID__c"] is DBNull ? null : reader["CustomerID__c"].ToString(),
                            CompanyRegistrationNumber__c = reader["CompanyRegistrationNumber__c"] is DBNull ? null : reader["CompanyRegistrationNumber__c"].ToString(),
                            errormsg = reader["errormsg"] is DBNull ? null : reader["errormsg"].ToString(),
                            dp_row_id = reader["dp_row_id"] is DBNull ? null : reader["dp_row_id"].ToString(),
                            fk_row_id = reader["fk_row_id"] is DBNull ? null : reader["fk_row_id"].ToString(),
                            ExternalID__c = reader["ExternalID__c"] is DBNull ? null : reader["ExternalID__c"].ToString(),
                            costcenterno = reader["costcenterno"] is DBNull ? null : reader["costcenterno"].ToString(),
                            dpid = reader["dpid"] is DBNull ? null : reader["dpid"].ToString(),
                            createdt = !(reader["createdt"] is DBNull) ? Convert.ToDateTime(reader["createdt"]) : (DateTime?)null,
                            updatedt = !(reader["updatedt"] is DBNull) ? Convert.ToDateTime(reader["updatedt"]) : (DateTime?)null
                        };
                    }

                }
            }

            return null;

        }

        public class SfAccountLocal
        {

            public string Id { get; set; }
            public string Name { get; set; }
            public string CustomerID__c { get; set; }
            public string CompanyRegistrationNumber__c { get; set; }
            public string errormsg { get; set; }
            public DateTime? createdt { get; set; }
            public DateTime? updatedt { get; set; }
            public string dp_row_id { get; set; }
            public string fk_row_id { get; set; }
            public string ExternalID__c { get; set; }
            public string costcenterno { get; set; }
            public string dpid { get; set; }



        }
    }
}