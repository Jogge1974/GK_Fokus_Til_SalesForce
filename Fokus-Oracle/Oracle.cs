using System;
using Oracle.ManagedDataAccess.Client;

namespace MigrateFokusToSF
{
    static class Oracle
    {


        public static OracleConnection ConnectOracle(string dataSource, string username, string password)
        {

            try
            {
                string connectionString = $"User Id={username};Password={password};Data Source={dataSource};Connection Timeout=60;Validate Connection=true;Pooling=False;";

                var connection = new OracleConnection(connectionString);
                connection.Open();

                return connection;
            }

            catch (Exception ex)
            {
                return null;
            }

        }

        /// <summary>
    /// Åpner Oracle-tilkobling fra innstillinger. / Opens an Oracle connection from settings.
    /// </summary>
        public static OracleConnection ConnectOracle(OracleSettings settings)
        {
            try
            {
                string connectionString = $"User Id={settings.Username};Password={settings.Password};Data Source={settings.DataSource};" + $"Connection Timeout={settings.ConnectionTimeout};Validate Connection={settings.ValidateConnection};Pooling={settings.Pooling};";

                var connection = new OracleConnection(connectionString);
                connection.Open();

                return connection;
            }

            catch (Exception ex)
            {
                return null;
            }
        }

    }
}