/* =============================================================================
   Endrer alle PRIMÆRNØKKEL-kolonner fra Latin1_General_BIN2 til
   Danish_Norwegian_CI_AS (case-insensitiv) — UNNTATT tbl_sf_user (som skal
   forbli case-sensitiv på upn).

   Nødvendig fordi de andre revert-scriptene hoppet over PK-kolonner (de ligger
   i en indeks/constraint). Her droppes PK-en, kolonnene endres, og PK-en
   gjenopprettes. Endrer IKKE data.

   Trygt: schemaet har ingen fremmednøkler. Kjør i SSMS mot gk-sqltst05\IAMTST.
   ============================================================================= */
USE sf_repos_test;
GO
SET NOCOUNT ON;

DECLARE @sql   NVARCHAR(MAX) = N'';
DECLARE @sch SYSNAME, @tbl SYSNAME, @pk SYSNAME, @oid INT, @iid INT, @full NVARCHAR(300), @cols NVARCHAR(MAX);

DECLARE cur CURSOR FAST_FORWARD FOR
    SELECT s.name, t.name, kc.name, t.object_id, kc.unique_index_id
    FROM sys.key_constraints kc
    JOIN sys.tables  t ON kc.parent_object_id = t.object_id
    JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE kc.type = 'PK'
      AND t.name <> 'tbl_sf_user'                 -- behold tbl_sf_user.upn som BIN2
      AND EXISTS (                                -- kun tabeller med minst én BIN2 PK-kolonne
          SELECT 1
          FROM sys.index_columns ic
          JOIN sys.columns c ON c.object_id = t.object_id AND c.column_id = ic.column_id
          WHERE ic.object_id = t.object_id AND ic.index_id = kc.unique_index_id
            AND c.collation_name = 'Latin1_General_BIN2');

OPEN cur;
FETCH NEXT FROM cur INTO @sch, @tbl, @pk, @oid, @iid;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @full = QUOTENAME(@sch) + N'.' + QUOTENAME(@tbl);

    -- 1) drop PK
    SET @sql += N'ALTER TABLE ' + @full + N' DROP CONSTRAINT ' + QUOTENAME(@pk) + N';' + CHAR(13) + CHAR(10);

    -- 2) endre hver BIN2 streng-PK-kolonne til CI (bevar type/lengde, PK = NOT NULL)
    SELECT @sql += N'ALTER TABLE ' + @full + N' ALTER COLUMN ' + QUOTENAME(c.name) + N' ' + ty.name
        + CASE
            WHEN ty.name IN ('nvarchar','nchar') AND c.max_length = -1 THEN N'(MAX)'
            WHEN ty.name IN ('nvarchar','nchar') THEN N'(' + CAST(c.max_length / 2 AS NVARCHAR(10)) + N')'
            WHEN ty.name IN ('varchar','char')   AND c.max_length = -1 THEN N'(MAX)'
            WHEN ty.name IN ('varchar','char')   THEN N'(' + CAST(c.max_length AS NVARCHAR(10)) + N')'
            ELSE N''
          END
        + N' COLLATE Danish_Norwegian_CI_AS NOT NULL;' + CHAR(13) + CHAR(10)
    FROM sys.index_columns ic
    JOIN sys.columns c ON c.object_id = @oid AND c.column_id = ic.column_id
    JOIN sys.types  ty ON c.user_type_id = ty.user_type_id
    WHERE ic.object_id = @oid AND ic.index_id = @iid
      AND ty.name IN ('nvarchar','nchar','varchar','char')
      AND c.collation_name = 'Latin1_General_BIN2';

    -- 3) gjenopprett PK (alle kolonner i original rekkefølge)
    SET @cols = STUFF((
        SELECT N', ' + QUOTENAME(c.name)
        FROM sys.index_columns ic
        JOIN sys.columns c ON c.object_id = @oid AND c.column_id = ic.column_id
        WHERE ic.object_id = @oid AND ic.index_id = @iid
        ORDER BY ic.key_ordinal
        FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N'');

    SET @sql += N'ALTER TABLE ' + @full + N' ADD CONSTRAINT ' + QUOTENAME(@pk)
              + N' PRIMARY KEY (' + @cols + N');' + CHAR(13) + CHAR(10);

    FETCH NEXT FROM cur INTO @sch, @tbl, @pk, @oid, @iid;
END
CLOSE cur;
DEALLOCATE cur;

-- PRINT @sql;   -- fjern kommentar for å inspisere før kjøring
EXEC sp_executesql @sql;
GO

-- Verifiser: eneste BIN2-kolonne skal nå være tbl_sf_user.upn --------------
SELECT s.name AS [schema], t.name AS [table], c.name AS [column], c.collation_name
FROM sys.columns c
JOIN sys.tables  t ON c.object_id = t.object_id
JOIN sys.schemas s ON t.schema_id = s.schema_id
JOIN sys.types  ty ON c.user_type_id = ty.user_type_id
WHERE ty.name IN ('nvarchar','varchar','char','nchar')
  AND c.collation_name = 'Latin1_General_BIN2'
ORDER BY t.name, c.name;
-- Forventet: én rad -> tbl_sf_user / upn
GO
