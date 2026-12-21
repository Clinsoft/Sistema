SET QUOTED_IDENTIFIER ON; SET XACT_ABORT ON;
IF COL_LENGTH('ChecklistsDesligamento','DataComunicacao') IS NULL ALTER TABLE ChecklistsDesligamento ADD DataComunicacao date NULL;
IF COL_LENGTH('ChecklistsDesligamento','Aviso') IS NULL ALTER TABLE ChecklistsDesligamento ADD Aviso nvarchar(20) NULL;
IF COL_LENGTH('ChecklistsDesligamento','Arquivo') IS NULL ALTER TABLE ChecklistsDesligamento ADD Arquivo nvarchar(80) NULL;
IF COL_LENGTH('ChecklistsDesligamento','ArquivoNome') IS NULL ALTER TABLE ChecklistsDesligamento ADD ArquivoNome nvarchar(200) NULL;
