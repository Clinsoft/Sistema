using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Fiscal.Entities;

/// <summary>NF-e (modelo 55) ou NFC-e (modelo 65).</summary>
public class NotaFiscal : Entity
{
    public Guid EmpresaId { get; private set; }
    public ModeloNF Modelo { get; private set; }
    public int Serie { get; private set; }
    public long Numero { get; private set; }
    public string? ChaveAcesso { get; private set; }
    public string? Protocolo { get; private set; }
    public StatusNF Status { get; private set; }
    public NaturezaOperacao NaturezaOperacao { get; private set; }
    public DateTime DataEmissao { get; private set; }
    public DateTime? DataSaida { get; private set; }

    // Destinatário
    public Guid? ClienteId { get; private set; }
    public string? CpfCnpjDestinatario { get; private set; }
    public string? NomeDestinatario { get; private set; }
    public string? EmailDestinatario { get; private set; }

    // NFC-e: consumidor pode informar CPF (PF) ou CNPJ alfanumérico (PJ) — NT 2013.001
    // CNPJ Alfanumérico (IN RFB 2.229/2024): raiz (pos. 1–8) aceita A–Z + 0–9 a partir de jul/2026
    public string? CpfCnpjConsumidor { get; private set; }

    // Totais — tributos atuais
    public decimal TotalProdutos { get; private set; }
    public decimal TotalDesconto { get; private set; }
    public decimal TotalIcms { get; private set; }
    public decimal TotalPis { get; private set; }
    public decimal TotalCofins { get; private set; }
    public decimal TotalNota { get; private set; }

    // ── REFORMA TRIBUTÁRIA (EC 132/2023) ──────────────────────────────
    // Zerados até SEFAZ publicar NT do novo leiaute XML (previsto 2026).
    public decimal TotalIbs { get; private set; }
    public decimal TotalCbs { get; private set; }
    public decimal TotalIs { get; private set; }
    public decimal TotalSplitPayment { get; private set; }

    // XML e PDF
    public string? XmlEnvio { get; private set; }
    public string? XmlRetorno { get; private set; }
    public string? MotivoRejeicao { get; private set; }
    public string? ChaveCartaCorrecao { get; private set; }

    // NFC-e: QR Code e URL de consulta (obrigatórios pela NT 2013.001 rev. 9)
    public string? QrCode { get; private set; }
    public string? UrlConsultaQrCode { get; private set; }

    // Venda de origem
    public Guid? VendaId { get; private set; }

    // Devolução ao fornecedor (NF-e de entrada→saída): finalidade 4 + referência à NF de compra
    public int Finalidade { get; private set; } = 1;          // 1=Normal, 4=Devolução
    public string? ChaveReferenciada { get; private set; }     // refNFe (chave da nota de entrada)
    public Guid? EntradaNFeId { get; private set; }

    // Destinatário contribuinte (endereço/IE) — usado na devolução ao fornecedor (mod 55)
    public string? IeDestinatario { get; private set; }
    public string? LogradouroDest { get; private set; }
    public string? NumeroDest { get; private set; }
    public string? BairroDest { get; private set; }
    public string? CodMunicipioDest { get; private set; }
    public string? MunicipioDest { get; private set; }
    public string? UfDest { get; private set; }
    public string? CepDest { get; private set; }

    private readonly List<ItemNotaFiscal> _itens = [];
    public IReadOnlyList<ItemNotaFiscal> Itens => _itens.AsReadOnly();

    private NotaFiscal() { }

    public static NotaFiscal Criar(Guid empresaId, ModeloNF modelo, int serie, long numero,
        NaturezaOperacao natureza, Guid? clienteId = null, Guid? vendaId = null)
        => new()
        {
            EmpresaId = empresaId, Modelo = modelo, Serie = serie, Numero = numero,
            NaturezaOperacao = natureza, Status = StatusNF.EmDigitacao,
            DataEmissao = DateTime.Now, ClienteId = clienteId, VendaId = vendaId
        };

    public void AdicionarItem(ItemNotaFiscal item)
    {
        _itens.Add(item);
        RecalcularTotais();
    }

    /// <summary>
    /// Iguala o total da nota ao valor efetivamente cobrado quando sobra diferença de
    /// CENTAVOS (arredondamento do peso/balança, ou cliente que paga 15,00 em 15,06),
    /// lançando-a como desconto no maior item. Sem isso a SEFAZ rejeita (cStat 865:
    /// pagamentos menores que o total da nota). Diferença maior que R$ 0,50 não é
    /// arredondamento: fica como está, para a rejeição aparecer.
    /// </summary>
    public void AjustarCentavosAoPago(decimal valorCobrado)
    {
        var diferenca = Math.Round(TotalNota - valorCobrado, 2);
        if (diferenca <= 0m || diferenca > 0.50m) return;
        var maior = _itens.OrderByDescending(i => i.ValorTotal).FirstOrDefault();
        if (maior is null || maior.ValorTotal <= diferenca) return;
        maior.AcrescentarDesconto(diferenca);
        RecalcularTotais();
    }

    /// <summary>Marca a nota como devolução (finNFe=4) referenciando a NF-e de entrada do fornecedor.</summary>
    public void DefinirDevolucao(string chaveEntrada, Guid entradaNFeId)
    {
        Finalidade = 4;
        ChaveReferenciada = new string((chaveEntrada ?? "").Where(char.IsDigit).ToArray());
        EntradaNFeId = entradaNFeId;
    }

    /// <summary>Destinatário contribuinte (fornecedor) com endereço e IE — para NF-e mod 55.</summary>
    public void DefinirDestinatarioContribuinte(string cnpj, string nome, string? ie,
        string? logradouro, string? numero, string? bairro, string? codMunicipio,
        string? municipio, string? uf, string? cep, string? email = null)
    {
        CpfCnpjDestinatario = cnpj;
        NomeDestinatario = nome;
        EmailDestinatario = email;
        IeDestinatario = ie;
        LogradouroDest = logradouro; NumeroDest = numero; BairroDest = bairro;
        CodMunicipioDest = codMunicipio; MunicipioDest = municipio; UfDest = uf; CepDest = cep;
    }

    public void DefinirDestinatario(string cpfCnpj, string nome, string? email = null)
    {
        CpfCnpjDestinatario = cpfCnpj;
        NomeDestinatario = nome;
        EmailDestinatario = email;
    }

    /// <param name="cpfOuCnpj">Somente dígitos/letras (sem máscara). CPF=11 chars, CNPJ=14 chars alfanum.</param>
    public void DefinirCpfCnpjConsumidor(string cpfOuCnpj) => CpfCnpjConsumidor = cpfOuCnpj.ToUpperInvariant();

    public void RegistrarQrCode(string qrCode, string urlConsulta)
    {
        QrCode = qrCode;
        UrlConsultaQrCode = urlConsulta;
    }

    public void RegistrarTransmissao(string chave, string xml)
    {
        ChaveAcesso = chave;
        XmlEnvio = xml;
        Status = StatusNF.Transmitindo;
    }

    public void RegistrarAutorizacao(string protocolo, string xmlRetorno)
    {
        Protocolo = protocolo;
        XmlRetorno = xmlRetorno;
        Status = StatusNF.Autorizada;
        DataSaida ??= DateTime.Now;
    }

    public void RegistrarRejeicao(string motivo, string xmlRetorno)
    {
        MotivoRejeicao = motivo;
        XmlRetorno = xmlRetorno;
        Status = StatusNF.Rejeitada;
    }

    public string? ProtocoloCancelamento { get; private set; }
    public string? JustificativaCancelamento { get; private set; }
    public DateTime? DataCancelamento { get; private set; }

    /// <summary>Cancelamento efetivado na SEFAZ (evento 110111): mantém o protocolo de
    /// autorização e registra o protocolo/justificativa do cancelamento.</summary>
    public void Cancelar(string protocoloCancelamento, string justificativa)
    {
        Status = StatusNF.Cancelada;
        ProtocoloCancelamento = protocoloCancelamento;
        JustificativaCancelamento = justificativa;
        DataCancelamento = DateTime.UtcNow;
    }

    /// <summary>Marca o número como inutilizado. Guarda o protocolo de homologação da SEFAZ
    /// (nProt do retInutNFe) e o XML de retorno, como comprovante fiscal.</summary>
    public void Inutilizar(string justificativa, string? protocolo = null, string? xmlRetorno = null)
    {
        Status = StatusNF.Inutilizada;
        MotivoRejeicao = justificativa;
        if (!string.IsNullOrWhiteSpace(protocolo)) Protocolo = protocolo;
        if (!string.IsNullOrWhiteSpace(xmlRetorno)) XmlRetorno = xmlRetorno;
    }

    public void RegistrarCartaCorrecao(string chave) => ChaveCartaCorrecao = chave;

    private void RecalcularTotais()
    {
        // Soma os produtos JÁ ARREDONDADOS por item (2 casas) — no XML cada <vProd>
        // vai arredondado, então o total precisa bater com a soma deles (senão cStat 564).
        TotalProdutos = _itens.Sum(i => Math.Round(i.Quantidade * i.ValorUnitario, 2, MidpointRounding.AwayFromZero));
        TotalDesconto = _itens.Sum(i => i.ValorDesconto);
        TotalIcms = _itens.Sum(i => i.ValorIcms);
        TotalPis = _itens.Sum(i => i.ValorPis);
        TotalCofins = _itens.Sum(i => i.ValorCofins);
        TotalNota = TotalProdutos - TotalDesconto;

        // Reforma: recalcula quando os campos passarem a ser preenchidos
        TotalIbs = _itens.Sum(i => i.ValorIbs);
        TotalCbs = _itens.Sum(i => i.ValorCbs);
        TotalIs = _itens.Sum(i => i.ValorIs);
        TotalSplitPayment = _itens.Sum(i => i.ValorRetidoSplitPayment);
    }
}

public enum ModeloNF { NFe = 55, NFCe = 65 }
public enum StatusNF { EmDigitacao, Transmitindo, Autorizada, Rejeitada, Cancelada, Inutilizada, DenegadaSefaz }
public enum NaturezaOperacao { VendaProduto = 1, VendaConsumidor = 2, Devolucao = 3, Transferencia = 4, Remessa = 5 }
