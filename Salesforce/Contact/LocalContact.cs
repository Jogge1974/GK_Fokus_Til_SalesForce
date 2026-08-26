using Microsoft.Data.SqlClient;

namespace MigrateFokusToSF
{

    public class SfContactLookupResult
    {
        public string SfContactId { get; set; }
        public string OwnerId { get; set; }
        public string SfAccountId { get; set; }
    }

    static class localSFContact
    {
        public static SfContactLookupResult GetContactByRowId(SqlConnection conn, string rowId)
        {

            using (var cmd = new SqlCommand(@"SELECT TOP (1) sf_contactid, ownerid, sf_accountid
         FROM tbl_sf_contact
         WHERE row_id = @rowid or fk_rowid = @rowid", conn))
            {

                cmd.Parameters.AddWithValue("@rowid", string.IsNullOrEmpty(rowId) ? global::System.DBNull.Value : rowId);

                using (var reader = cmd.ExecuteReader())
                {

                    if (!reader.Read())
                    {
                        return null;
                    }

                    var result = new SfContactLookupResult()
                    {
                        SfContactId = GetSafeString(reader, "sf_contactid"),
                        OwnerId = GetSafeString(reader, "ownerid"),
                        SfAccountId = GetSafeString(reader, "sf_accountid")
                    };

                    return result;

                }
            }

        }
        private static string GetSafeString(SqlDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);

            if (reader.IsDBNull(ordinal))
            {
                return null;
            }

            string value = reader.GetString(ordinal).Trim();

            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return value;
        }


    }
}