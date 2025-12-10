/*
    Title: Duplicate Remover
    Description: Deletes rows marked as duplicates and cleans up the marker column.
*/

----------------------------------------------------
-- 1. CONFIGURATION
----------------------------------------------------
DECLARE @TableName NVARCHAR(128) = 'YourTableName'; -- Enter your table name here
DECLARE @SchemaName NVARCHAR(128) = 'dbo';          -- Enter schema

----------------------------------------------------
-- 2. EXECUTION
----------------------------------------------------
DECLARE @SQL NVARCHAR(MAX);
DECLARE @FullTableName NVARCHAR(256) = QUOTENAME(@SchemaName) + '.' + QUOTENAME(@TableName);

-- Check if the column exists before attempting logic
IF NOT EXISTS (
    SELECT 1 
    FROM sys.columns 
    WHERE object_id = OBJECT_ID(@FullTableName) 
      AND name = 'IsDuplicate'
)
BEGIN
    PRINT 'Error: Column [IsDuplicate] does not exist on table ' + @FullTableName + '. Please run the Identification script first.';
    RETURN;
END

-- A. Delete the Duplicates
SET @SQL = 'DELETE FROM ' + @FullTableName + ' WHERE IsDuplicate = 1;';
PRINT 'Deleting rows marked as IsDuplicate = 1...';
EXEC sp_executesql @SQL;
PRINT 'Deletion complete.';

-- B. Remove the Helper Column
SET @SQL = 'ALTER TABLE ' + @FullTableName + ' DROP COLUMN IsDuplicate;';
PRINT 'Dropping [IsDuplicate] column...';
EXEC sp_executesql @SQL;
PRINT 'Cleanup complete.';
