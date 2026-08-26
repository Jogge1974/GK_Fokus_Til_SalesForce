/* =============================================================================
   REVERTERER kollasjonen: hele basen tilbake til case-INSENSITIV
   (Danish_Norwegian_CI_AS), MEN beholder tbl_sf_user.upn som case-sensitiv
   (Latin1_General_BIN2), fordi SF har både 'AS6442@..' og 'as6442@..'.

   Grunn: en case-sensitiv DB gjør også KOLONNENAVN case-sensitive, så appens
   SQL ('Name' vs 'name') feiler med "Invalid column name". Kun tbl_sf_user.upn
   trenger case-sensitivitet – alt annet skal være case-insensitivt.

   Kjør i SSMS mot gk-sqltst05\IAMTST. Endrer IKKE data.
   ============================================================================= */

-- 1) DB-standard tilbake til case-insensitiv --------------------------------
USE master;
GO
ALTER DATABASE sf_repos_test SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
GO
ALTER DATABASE sf_repos_test COLLATE Danish_Norwegian_CI_AS;
GO
ALTER DATABASE sf_repos_test SET MULTI_USER;
GO

-- 2) Alle strengkolonner tilbake til CI, UNNTATT tbl_sf_user.upn ------------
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
    + N' COLLATE Danish_Norwegian_CI_AS '
    + CASE WHEN c.is_nullable = 1 THEN N'NULL' ELSE N'NOT NULL' END
    + N';' + CHAR(13) + CHAR(10)
FROM sys.columns c
JOIN sys.tables   t  ON c.object_id = t.object_id
JOIN sys.schemas  s  ON t.schema_id = s.schema_id
JOIN sys.types    ty ON c.user_type_id = ty.user_type_id
WHERE ty.name IN ('nvarchar','varchar','char','nchar')
  AND c.collation_name IS NOT NULL
  AND c.collation_name <> 'Danish_Norwegian_CI_AS'
  -- behold tbl_sf_user.upn som BIN2 (case-sensitiv):
  AND NOT (t.name = 'tbl_sf_user' AND c.name = 'upn')
  -- hopp over indekserte kolonner (ekstra sikring):
  AND NOT EXISTS (
        SELECT 1 FROM sys.index_columns ic
        WHERE ic.object_id = c.object_id AND ic.column_id = c.column_id
  )
ORDER BY t.name, c.column_id;

-- PRINT @sql;   -- fjern kommentar for å inspisere først

IF LEN(@sql) > 0
    EXEC sp_executesql @sql;
ELSE
    PRINT 'Ingen kolonner å endre.';
GO

-- 3) Verifiser: eneste BIN2-kolonne skal være tbl_sf_user.upn --------------
SELECT s.name AS [schema], t.name AS [table], c.name AS [column], c.collation_name
FROM sys.columns c
JOIN sys.tables   t ON c.object_id = t.object_id
JOIN sys.schemas  s ON t.schema_id = s.schema_id
JOIN sys.types    ty ON c.user_type_id = ty.user_type_id
WHERE ty.name IN ('nvarchar','varchar','char','nchar')
  AND c.collation_name = 'Latin1_General_BIN2'
ORDER BY t.name, c.name;
-- Forventet: én rad -> tbl_sf_user.upn
GO
