/*
    Title: Dynamic Duplicate Identifier
    Description: Identifies duplicate rows based on specific criteria and marks them in a new column.
*/

----------------------------------------------------
-- 1. CONFIGURATION VARIABLES
----------------------------------------------------
DECLARE @TableName NVARCHAR(128) = 'YourTableName'; -- Enter your table name here
DECLARE @SchemaName NVARCHAR(128) = 'dbo';          -- Enter schema (usually dbo)
DECLARE @IgnoreColumns NVARCHAR(MAX) = 'ID, CreatedDate, ModifiedDate'; -- CSV list of columns to ignore when comparing data
DECLARE @AddDupColumn BIT = 1;                      -- 1 = Add/Update 'IsDuplicate' column, 0 = Just Select results
DECLARE @KeepLatest BIT = 1;                        -- 1 = Keep Latest (Max value of ignored col is original), 0 = Keep First

----------------------------------------------------
-- 2. DYNAMIC LOGIC (Do not edit below unless necessary)
----------------------------------------------------
DECLARE @SQL NVARCHAR(MAX);
DECLARE @CheckCols NVARCHAR(MAX);
DECLARE @OrderCols NVARCHAR(MAX);
DECLARE @OrderDirection NVARCHAR(4);

-- Set Order Direction based on @KeepLatest strategy
-- If keeping latest, we ORDER DESC so the "Newest" gets Row_Number 1 (The Keeper)
-- If keeping first, we ORDER ASC so the "Oldest" gets Row_Number 1 (The Keeper)
SET @OrderDirection = CASE WHEN @KeepLatest = 1 THEN 'DESC' ELSE 'ASC' END;

-- Get the Object ID
DECLARE @ObjectID INT = OBJECT_ID(QUOTENAME(@SchemaName) + '.' + QUOTENAME(@TableName));

IF @ObjectID IS NULL
BEGIN
    PRINT 'Error: Table not found.';
    RETURN;
END

-- A. Build list of columns to CHECK for duplicates (All columns MINUS Ignored columns)
SELECT @CheckCols = STRING_AGG(QUOTENAME(c.name), ', ')
FROM sys.columns c
WHERE c.object_id = @ObjectID
  AND c.name NOT IN (SELECT TRIM(value) FROM STRING_SPLIT(@IgnoreColumns, ','));

-- B. Build list of columns to ORDER BY (The Ignored columns) to determine "Original"
SELECT @OrderCols = STRING_AGG(QUOTENAME(c.name) + ' ' + @OrderDirection, ', ')
FROM sys.columns c
WHERE c.object_id = @ObjectID
  AND c.name IN (SELECT TRIM(value) FROM STRING_SPLIT(@IgnoreColumns, ','));

-- Fallback: If no order columns (e.g. strict duplicate), select NULL to satisfy syntax
IF @OrderCols IS NULL SET @OrderCols = '(SELECT NULL)';

PRINT 'Checking for duplicates on: ' + @CheckCols;
PRINT 'Ordering preference based on: ' + @OrderCols;

----------------------------------------------------
-- 3. EXECUTION
----------------------------------------------------

IF @AddDupColumn = 1
BEGIN
    -- 1. Check if 'IsDuplicate' column exists, if not, add it
    IF NOT EXISTS (
        SELECT 1 FROM sys.columns 
        WHERE object_id = @ObjectID AND name = 'IsDuplicate'
    )
    BEGIN
        SET @SQL = 'ALTER TABLE ' + QUOTENAME(@SchemaName) + '.' + QUOTENAME(@TableName) + ' ADD IsDuplicate BIT DEFAULT 0;';
        EXEC sp_executesql @SQL;
        PRINT 'Column [IsDuplicate] added.';
    END

    -- 2. Update the column
    -- Logic: Partition by content columns, Order by ignored columns. 
    -- ROW_NUMBER() = 1 is the "Original", > 1 are duplicates.
    SET @SQL = '
        WITH CTE AS (
            SELECT 
                IsDuplicate,
                ROW_NUMBER() OVER (
                    PARTITION BY ' + @CheckCols + ' 
                    ORDER BY ' + @OrderCols + '
                ) as RowNum
            FROM ' + QUOTENAME(@SchemaName) + '.' + QUOTENAME(@TableName) + '
        )
        UPDATE CTE 
        SET IsDuplicate = CASE WHEN RowNum > 1 THEN 1 ELSE 0 END;
    ';

    PRINT 'Updating duplicate status...';
    EXEC sp_executesql @SQL;
    PRINT 'Update Complete. Check the table.';
END
ELSE
BEGIN
    -- Just Select and Show
    SET @SQL = '
        SELECT *,
            CASE WHEN ROW_NUMBER() OVER (
                PARTITION BY ' + @CheckCols + ' 
                ORDER BY ' + @OrderCols + '
            ) > 1 THEN ''Duplicate'' ELSE ''Original'' END as Status
        FROM ' + QUOTENAME(@SchemaName) + '.' + QUOTENAME(@TableName) + '
        ORDER BY ' + @CheckCols + ';
    ';
    EXEC sp_executesql @SQL;
END
