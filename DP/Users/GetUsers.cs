using Microsoft.Data.SqlClient;

namespace MigrateFokusToSF
{

    public static class GetUsers
    {
        public class DpUser
        {

            // -----------------------------
            // Primary key
            // -----------------------------
            public string Id { get; set; }

            // -----------------------------
            // Basic identity
            // -----------------------------
            public string Nr { get; set; }
            public string FirstName { get; set; }
            public string LastName { get; set; }
            public string FullName { get; set; }
            public string Gender { get; set; }
            public string BirthDate { get; set; }

            // -----------------------------
            // Organization
            // -----------------------------
            public string CompanyId { get; set; }
            public string DepartmentId { get; set; }
            public string LanguageCode { get; set; }
            public string PersonalType { get; set; }

            // -----------------------------
            // Contact
            // -----------------------------
            public string MobileNr { get; set; }
            public string PrivateMobileNr { get; set; }
            public string PrivateEmail { get; set; }
            public string WorkEmail { get; set; }
            public string UserPrincipalName { get; set; }

            // -----------------------------
            // JSON fields (stored as TEXT)
            // -----------------------------
            public string Address { get; set; }
            public string Employment { get; set; }
            public string ExternalSystemIds { get; set; }
            public string LastUpdated { get; set; }

            // -----------------------------
            // Audit
            // -----------------------------
            public string CreatedAtUtc { get; set; }
            public string CreatedBy { get; set; }
            public string UpdatedAtUtc { get; set; }
            public string UpdatedBy { get; set; }

            public string ETag { get; set; }

        }


        public static DpUser GetDpUser(string nr, SqlConnection conn)
        {

            var cmd = conn.CreateCommand();
            cmd.CommandText = @"
        SELECT *
        FROM tbl_dP_Users
        WHERE nr = @nr
    ";
            cmd.Parameters.AddWithValue("@nr", nr);

            using (var reader = cmd.ExecuteReader())
            {
                if (!reader.Read())
                    return null;

                var u = new DpUser()
                {
                    Id = reader["id"].ToString(),
                    Nr = reader["nr"].ToString(),
                    FirstName = reader["firstName"].ToString(),
                    LastName = reader["lastName"].ToString(),
                    FullName = reader["fullName"].ToString(),
                    Gender = reader["gender"].ToString(),
                    BirthDate = reader["birthDate"].ToString(),
                    CompanyId = reader["companyId"].ToString(),
                    DepartmentId = reader["departmentId"].ToString(),
                    LanguageCode = reader["languageCode"].ToString(),
                    PersonalType = reader["personalType"].ToString(),
                    MobileNr = reader["mobileNr"].ToString(),
                    PrivateMobileNr = reader["privateMobileNr"].ToString(),
                    PrivateEmail = reader["privateEmail"].ToString(),
                    WorkEmail = reader["workEmail"].ToString(),
                    UserPrincipalName = reader["userPrincipalName"].ToString(),
                    Address = reader["address"].ToString(),
                    Employment = reader["employment"].ToString(),
                    ExternalSystemIds = reader["externalSystemIds"].ToString(),
                    LastUpdated = reader["lastUpdated"].ToString(),
                    CreatedAtUtc = reader["createdAtUtc"].ToString(),
                    CreatedBy = reader["createdBy"].ToString(),
                    UpdatedAtUtc = reader["updatedAtUtc"].ToString(),
                    UpdatedBy = reader["updatedBy"].ToString(),
                    ETag = reader["eTag"].ToString()
                };

                return u;
            }
        }



    }
}