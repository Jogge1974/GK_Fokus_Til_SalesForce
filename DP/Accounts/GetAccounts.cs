using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace MigrateFokusToSF
{

    static class GetAccounts
    {
        public static DataRow Get_dPCustomer(SqlConnection connection, string oNum, string reskontro, string orgno)
        {

            string sql = @"
SELECT TOP (1) *
FROM tbl_dP_customers
WHERE
    (companyRegistrationNumber = @orgno AND customerId = @reskontro)
    OR (id = @oNum);
";

            var cmd = connection.CreateCommand();
            cmd.CommandText = sql;

            cmd.Parameters.AddWithValue("@oNum", oNum);
            cmd.Parameters.AddWithValue("@reskontro", reskontro);
            cmd.Parameters.AddWithValue("@orgno", orgno);

            var adapter = new SqlDataAdapter(cmd);
            var dt = new DataTable();

            adapter.Fill(dt);

            if (dt.Rows.Count == 0)
            {
                return null;
            }

            return dt.Rows[0];

        }
        public static DataRow Get_dPCustomerByReskontro(SqlConnection connection, string reskontro)
        {

            string sql = @"
SELECT TOP (1) *
FROM tbl_dP_customers
WHERE
    (customerId = @reskontro);
";

            var cmd = connection.CreateCommand();
            cmd.CommandText = sql;


            cmd.Parameters.AddWithValue("@reskontro", reskontro);

            var adapter = new SqlDataAdapter(cmd);
            var dt = new DataTable();

            adapter.Fill(dt);

            if (dt.Rows.Count == 0)
            {
                return null;
            }

            return dt.Rows[0];

        }

        /// <summary>
        /// dP-kunde slik den står i MÅL-miljøet (tbl_dp_customers_target, TEST eller PROD - se apiurl brukt
        /// i MigrateAccountData) - for å avgjøre om mål-miljøet allerede er oppdatert. Slår KUN opp på
        /// reskontro (customerId), IKKE dP sin egen id/dpid: dpid i tbl_sf_accounts er alltid PROD sin id
        /// (kilden), mens TEST/PROD har hver sin id-serie for "samme" kunde - reskontro er det eneste
        /// feltet som er stabilt på tvers av miljøene.
        /// </summary>
        public static DataRow Get_dPCustomerTarget(SqlConnection connection, string reskontro)
        {

            string sql = @"IF OBJECT_ID(N'tbl_dp_customers_target', N'U') IS NULL
    SELECT TOP (0) NULL AS customerId, NULL AS id, NULL AS companyRegistrationNumber, NULL AS name, NULL AS ownerId, NULL AS externalSystemIds, NULL AS industry
ELSE
    SELECT TOP (1) * FROM tbl_dp_customers_target WHERE customerId = @reskontro;";

            var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("@reskontro", reskontro);

            var adapter = new SqlDataAdapter(cmd);
            var dt = new DataTable();

            adapter.Fill(dt);

            if (dt.Rows.Count == 0)
            {
                return null;
            }

            return dt.Rows[0];

        }

        public static MigrateAccount.SfAccount Get_SFAccountByCustomerSFID(string customerId, SqlConnection conn)
        {

            // Slår opp på reskontro (CustomerID__c), IKKE dP sin egen id/dpid - se Get_SFAccountByCustomerIDv3.
            string query = "SELECT * FROM tbl_sf_accounts WHERE CustomerID__c = @customerId";

            var cmd = conn.CreateCommand();
            cmd.CommandText = query;
            cmd.Parameters.Add(new SqlParameter("@customerId", customerId));

            var reader = cmd.ExecuteReader();

            MigrateAccount.SfAccount result = null;

            if (reader.Read())
            {
                result = new MigrateAccount.SfAccount()
                {
                    Id = reader["Id"].ToString(),
                    Name = reader["Name"].ToString(),
                    CustomerID__c = reader["CustomerID__c"].ToString(),
                    Industry = reader["Industry"].ToString(),
                    CompanyRegistrationNumber__c = reader["CompanyRegistrationNumber__c"].ToString(),
                    Ownerid = reader["owner"] is DBNull ? null : reader["owner"].ToString(),
                    errormsg = reader["errormsg"] is DBNull ? null : reader["errormsg"].ToString(),
                    fk_row_id = reader["fk_row_id"] is DBNull ? null : reader["fk_row_id"].ToString(),
                    dp_row_id = reader["dp_row_id"] is DBNull ? null : reader["dp_row_id"].ToString(),
                    ExternalID__c = reader["ExternalID__c"] is DBNull ? null : reader["ExternalID__c"].ToString(),
                    dpid = reader["dpid"] is DBNull ? null : reader["dpid"].ToString()
                };
            }

            reader.Close();
            return result;

        }

        public static MigrateAccount.KundToUpdate GetTempKund(string customerId, SqlConnection conn)
        {
            string query = $"SELECT kundnr, salesforce_dp_id FROM tbl_temp_privatkunder WHERE kundnr = {customerId}";
            var cmd = conn.CreateCommand();
            cmd.CommandText = query;
            var reader = cmd.ExecuteReader();

            MigrateAccount.KundToUpdate result = null;

            if (reader.Read())
            {
                result = new MigrateAccount.KundToUpdate()
                {
                    kundnr = reader["kundnr"].ToString(),
                    salesforce_dp_id = reader["salesforce_dp_id"].ToString()
                };
            }

            reader.Close();
            return result;

        }



    }
}