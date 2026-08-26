using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;

namespace MigrateFokusToSF
{
    static class SqlSchemaTools
    {
        public static void CompareTestVsProd(string prodConnString, string testConnString)
        {
            using (var prod = new SqlConnection(prodConnString))
            using (var test = new SqlConnection(testConnString))
            {
                prod.Open();
                test.Open();
                LogHelper.WriteLine($"Sammenligner PROD [{prod.Database}] vs TEST [{test.Database}]");

                int added = 0;
                int missingTables = 0;
                int extraInTest = 0;

                foreach (var table in GetSqlTables(prod))
                {
                    try
                    {
                        if (!SqlTableExists(test, table))
                        {
                            LogHelper.WriteLine($" [TABELL MANGLER I TEST] {table}");
                            missingTables += 1;
                            continue;
                        }

                        var prodCols = GetSqlColumnsWithType(prod, table);
                        var testCols = GetSqlColumnNames(test, table);
                        foreach (var col in prodCols)
                        {
                            if (testCols.Contains(col.Name))
                                continue;

                            using (var cmd = test.CreateCommand())
                            {
                                cmd.CommandText = $"ALTER TABLE [dbo].[{table}] ADD [{col.Name}] {col.Ddl} NULL;";
                                cmd.ExecuteNonQuery();
                            }
                            LogHelper.WriteLine($" + LAGT TIL {table}.{col.Name} {col.Ddl}");
                            added += 1;
                        }
                    }
                    catch (Exception ex)
                    {
                        LogHelper.WriteLine($" - {table}: FEIL - {ex.Message}");
                    }
                }

                foreach (var table in GetSqlTables(test))
                {
                    if (!SqlTableExists(prod, table))
                        continue;
                    var prodNames = GetSqlColumnNames(prod, table);
                    foreach (var col in GetSqlColumnsWithType(test, table))
                    {
                        if (!prodNames.Contains(col.Name))
                        {
                            LogHelper.WriteLine($"   (kun i test) {table}.{col.Name}");
                            extraInTest += 1;
                        }
                    }
                }

                LogHelper.WriteLine($"Ferdig: {added} kolonner lagt til i test, {missingTables} tabeller mangler i test, {extraInTest} kolonner kun i test.");
            }
        }

        private static List<string> GetSqlTables(SqlConnection sql)
        {
            var result = new List<string>();
            using (var cmd = sql.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sys.tables WHERE schema_id = SCHEMA_ID('dbo') ORDER BY name;";
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        result.Add(reader.GetString(0));
                }
            }
            return result;
        }

        private static List<(string Name, string Ddl)> GetSqlColumnsWithType(SqlConnection sql, string table)
        {
            var result = new List<(string Name, string Ddl)>();
            using (var cmd = sql.CreateCommand())
            {
                cmd.CommandText = @"SELECT c.name, ty.name AS typ, c.max_length, c.precision, c.scale
FROM sys.columns c JOIN sys.types ty ON c.user_type_id = ty.user_type_id
WHERE c.object_id = OBJECT_ID(@t, N'U')
ORDER BY c.column_id;";
                cmd.Parameters.AddWithValue("@t", $"[dbo].[{table}]");
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var name = reader.GetString(0);
                        var type = reader.GetString(1).ToLowerInvariant();
                        var maxLen = Convert.ToInt32(reader["max_length"]);
                        var precision = Convert.ToInt32(reader["precision"]);
                        var scale = Convert.ToInt32(reader["scale"]);
                        string ddl = type switch
                        {
                            "nvarchar" or "nchar" => type + (maxLen == -1 ? "(MAX)" : $"({maxLen / 2})"),
                            "varchar" or "char" or "binary" or "varbinary" => type + (maxLen == -1 ? "(MAX)" : $"({maxLen})"),
                            "decimal" or "numeric" => $"{type}({precision},{scale})",
                            _ => type
                        };
                        result.Add((name, ddl));
                    }
                }
            }
            return result;
        }

        private static bool SqlTableExists(SqlConnection sql, string table)
        {
            using (var cmd = sql.CreateCommand())
            {
                cmd.CommandText = "SELECT CASE WHEN OBJECT_ID(@t, N'U') IS NULL THEN 0 ELSE 1 END;";
                cmd.Parameters.AddWithValue("@t", $"[dbo].[{table}]");
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static HashSet<string> GetSqlColumnNames(SqlConnection sql, string table)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = sql.CreateCommand())
            {
                cmd.CommandText = "SELECT c.name FROM sys.columns c WHERE c.object_id = OBJECT_ID(@t, N'U');";
                cmd.Parameters.AddWithValue("@t", $"[dbo].[{table}]");
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        result.Add(reader.GetString(0));
                }
            }
            return result;
        }
    }
}
