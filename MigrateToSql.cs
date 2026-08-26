namespace MigrateFokusToSF
{
    /// <summary>
    /// SQL Server-ersättningen för VB-projektets äldre SQLite-migreringsverktyg.
    /// Applikationsdata migreras inte längre från en SQLite-fil; schemakontrollen
    /// mellan TEST och PROD finns kvar och arbetar enbart mot SQL Server.
    /// </summary>
    static class MigrateToSql
    {
        public static void CompareTestVsProd(string prodConnectionString, string testConnectionString)
        {
            SqlSchemaTools.CompareTestVsProd(prodConnectionString, testConnectionString);
        }
    }
}
