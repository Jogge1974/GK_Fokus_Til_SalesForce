
// === ServiceNext build 2026-08-13-AE — nyeste kode; verifiser mot siste git-commit ===
using Microsoft.Data.SqlClient;

namespace MigrateFokusToSF
{

    /// <summary>
/// Connection-factory for SQL Server. / Connection factory for SQL Server.
/// </summary>
    public static class Database
    {

        private static string _connString;

        /// <summary>Setter connection string (kalles ved oppstart). / Sets the connection string (called at startup).</summary>
        public static void Init(string connString)
        {
            _connString = connString;
        }

        /// <summary>Ny (uåpnet) SqlConnection. / New (unopened) SqlConnection.</summary>
        public static SqlConnection NewConnection()
        {
            return new SqlConnection(_connString);
        }

    }
}