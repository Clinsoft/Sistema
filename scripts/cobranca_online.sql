-- Fase 2: cobranca ONLINE (Pix/cartao Rede) — colunas em Vendas + migration eco-prod.
-- Rodar em PRODUCAO ANTES de subir o codigo. Seguro com o codigo antigo no ar. Idempotente.
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

IF COL_LENGTH('Vendas','CobrancaMetodo') IS NULL
  ALTER TABLE Vendas ADD CobrancaMetodo nvarchar(max) NULL;
IF COL_LENGTH('Vendas','CobrancaTid') IS NULL
  ALTER TABLE Vendas ADD CobrancaTid nvarchar(max) NULL;
IF COL_LENGTH('Vendas','CobrancaCopiaCola') IS NULL
  ALTER TABLE Vendas ADD CobrancaCopiaCola nvarchar(max) NULL;
IF COL_LENGTH('Vendas','CobrancaStatus') IS NULL
  ALTER TABLE Vendas ADD CobrancaStatus int NULL;

DECLARE @pv nvarchar(32) = (SELECT TOP 1 ProductVersion FROM __EFMigrationsHistory ORDER BY MigrationId DESC);
IF NOT EXISTS (SELECT 1 FROM __EFMigrationsHistory WHERE MigrationId='20261201184012_Add_Venda_CobrancaOnline')
  INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion)
  VALUES ('20261201184012_Add_Venda_CobrancaOnline', ISNULL(@pv,'8.0.0'));

PRINT 'OK — colunas de cobranca online + migration registrada.';
