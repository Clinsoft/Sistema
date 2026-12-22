SET QUOTED_IDENTIFIER ON; SET XACT_ABORT ON;
IF COL_LENGTH('ChecklistsDesligamento','ExameToken') IS NULL ALTER TABLE ChecklistsDesligamento ADD ExameToken nvarchar(64) NULL;
