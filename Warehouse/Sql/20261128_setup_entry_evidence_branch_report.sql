use warehouses;
/* Ejecutar en la base de datos warehouses. Este archivo se mantiene local y no se sube a Git. */
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('dbo.setup') AND name = 'enable_entry_evidence'
)
BEGIN
    ALTER TABLE dbo.setup ADD enable_entry_evidence BIT NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('dbo.setup') AND name = 'enable_branch_pdf_report'
)
BEGIN
    ALTER TABLE dbo.setup ADD enable_branch_pdf_report BIT NOT NULL DEFAULT 1;
END;
