/* =============================================================================
   Setter test-basen (og alle eksisterende strengkolonner) til Latin1_General_BIN2
   for å matche SQLite sin binære (case-sensitive) semantikk og fjerne
   kollasjons-konflikter i join/sammenligninger.

   Kjør i SSMS mot riktig instans (gk-sqltst05\IAMTST). Endrer IKKE data.
   Trygt fordi: PK-kolonner er allerede BIN2; ikke-PK strengkolonner er
   NVARCHAR(MAX) og ligger derfor ikke i noen indeks (kan endres direkte).
   ============================================================================= */

-- 1) Endre databasens standardkollasjon (krever enerett -> single user) -----
USE master;
GO
ALTER DATABASE sf_repos_test SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
GO
ALTER DATABASE sf_repos_test COLLATE Latin1_General_BIN2;
GO
ALTER DATABASE sf_repos_test SET MULTI_USER;
GO

-- 2) Endre alle eksisterende strengkolonner som ikke allerede er BIN2 --------
USE sf_repos_test;
GO
SET NOCOUNT ON;

DECLARE @sql NVARCHAR(MAX) = N'';

SELECT @sql += N'ALTER TABLE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name)
    + N' ALTER COLUMN ' + QUOTENAME(c.name) + N' ' + ty.name
    + CASE
        WHEN ty.name IN ('nvarchar','nchar') AND c.max_length = -1 THEN N'(MAX)'
        WHEN ty.name IN ('nvarchar','nchar') THEN N'(' + CAST(c.max_length / 2 AS NVARCHAR(10)) + N')'
        WHEN ty.name IN ('varchar','char')   AND c.max_length = -1 THEN N'(MAX)'
        WHEN ty.name IN ('varchar','char')   THEN N'(' + CAST(c.max_length AS NVARCHAR(10)) + N')'
        ELSE N''
      END
    + N' COLLATE Latin1_General_BIN2 '
    + CASE WHEN c.is_nullable = 1 THEN N'NULL' ELSE N'NOT NULL' END
    + N';' + CHAR(13) + CHAR(10)
FROM sys.columns c
JOIN sys.tables   t  ON c.object_id = t.object_id
JOIN sys.schemas  s  ON t.schema_id = s.schema_id
JOIN sys.types    ty ON c.user_type_id = ty.user_type_id
WHERE ty.name IN ('nvarchar','varchar','char','nchar')
  AND c.collation_name IS NOT NULL
  AND c.collation_name <> 'Latin1_General_BIN2'
  -- hopp over kolonner som er nøkkel i en indeks (skal ikke finnes for MAX,
  -- men en ekstra sikring mot 'kan ikke endre indeksert kolonne'-feil):
  AND NOT EXISTS (
        SELECT 1
        FROM sys.index_columns ic
        WHERE ic.object_id = c.object_id
          AND ic.column_id = c.column_id
  )
ORDER BY t.name, c.column_id;

-- Se hva som skal kjøres (fjern kommentaren under for å inspisere først):
-- PRINT @sql;

IF LEN(@sql) > 0
    EXEC sp_executesql @sql;
ELSE
    PRINT 'Ingen kolonner å endre – alt er allerede Latin1_General_BIN2.';
GO

-- 3) Verifiser: skal returnere 0 rader hvis alt er BIN2 --------------------
SELECT s.name AS [schema], t.name AS [table], c.name AS [column], c.collation_name
FROM sys.columns c
JOIN sys.tables   t ON c.object_id = t.object_id
JOIN sys.schemas  s ON t.schema_id = s.schema_id
JOIN sys.types    ty ON c.user_type_id = ty.user_type_id
WHERE ty.name IN ('nvarchar','varchar','char','nchar')
  AND c.collation_name IS NOT NULL
  AND c.collation_name <> 'Latin1_General_BIN2'
ORDER BY t.name, c.name;
GO
