-- Fase 1 Entrega (tele-entrega): colunas em Vendas + registro da migration no eco-prod.
-- Rodar em PRODUCAO ANTES de subir o codigo novo (prod nao auto-aplica migrations).
-- Seguro rodar com o codigo antigo no ar (ele ignora as colunas novas). Idempotente.
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

IF COL_LENGTH('Vendas','EhEntrega') IS NULL
  ALTER TABLE Vendas ADD EhEntrega bit NOT NULL CONSTRAINT DF_Vendas_EhEntrega DEFAULT 0;
IF COL_LENGTH('Vendas','TaxaEntrega') IS NULL
  ALTER TABLE Vendas ADD TaxaEntrega decimal(18,2) NOT NULL CONSTRAINT DF_Vendas_TaxaEntrega DEFAULT 0;
IF COL_LENGTH('Vendas','EntregaNome') IS NULL
  ALTER TABLE Vendas ADD EntregaNome nvarchar(max) NULL;
IF COL_LENGTH('Vendas','EntregaTelefone') IS NULL
  ALTER TABLE Vendas ADD EntregaTelefone nvarchar(max) NULL;
IF COL_LENGTH('Vendas','EntregaEndereco') IS NULL
  ALTER TABLE Vendas ADD EntregaEndereco nvarchar(max) NULL;
IF COL_LENGTH('Vendas','EntregaStatus') IS NULL
  ALTER TABLE Vendas ADD EntregaStatus int NULL;

-- Registra a migration do eco-prod no historico (prod nao auto-aplica).
DECLARE @pv nvarchar(32) = (SELECT TOP 1 ProductVersion FROM __EFMigrationsHistory ORDER BY MigrationId DESC);
IF NOT EXISTS (SELECT 1 FROM __EFMigrationsHistory WHERE MigrationId='20261201172504_Add_Venda_Entrega')
  INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion)
  VALUES ('20261201172504_Add_Venda_Entrega', ISNULL(@pv,'8.0.0'));

PRINT 'OK — colunas de entrega + migration registrada.';
