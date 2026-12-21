SET QUOTED_IDENTIFIER ON; SET XACT_ABORT ON;
IF COL_LENGTH('FichasColaborador','ChecklistDispensadoEm') IS NULL ALTER TABLE FichasColaborador ADD ChecklistDispensadoEm datetime2 NULL;
