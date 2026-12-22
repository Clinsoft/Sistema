using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>Feriado (nacional/estadual/municipal). LocalEstoqueId nulo = vale para todas as lojas.</summary>
public class Feriado : Entity
{
    public Guid EmpresaId { get; set; }
    public DateTime Data { get; set; }
    public string Nome { get; set; } = "";
    public Guid? LocalEstoqueId { get; set; }
}

/// <summary>Compensação de quem trabalhou no feriado: pagar em dobro ou dar folga compensatória.</summary>
public class FeriadoTrabalhado : Entity
{
    public Guid EmpresaId { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTime Data { get; set; }
    public string Compensacao { get; set; } = "";   // Dobra | Folga
    public DateTime? FolgaEm { get; set; }
    public string? Observacao { get; set; }
    public string? DefinidoPor { get; set; }
}

/// <summary>Holerite (recibo de pagamento) em PDF, com ciência da colaboradora.</summary>
public class Holerite : Entity
{
    public Guid EmpresaId { get; set; }
    public Guid UsuarioId { get; set; }
    public int Ano { get; set; }
    public int Mes { get; set; }
    public string Tipo { get; set; } = "Mensal";     // Mensal | Adiantamento | 13º 1ª parcela | 13º 2ª parcela | Férias | Rescisão
    public string Arquivo { get; set; } = "";
    public string ArquivoNome { get; set; } = "";
    public string ArquivoHash { get; set; } = "";
    public DateTime? CienteEm { get; set; }
    public string? CienteIp { get; set; }
}

/// <summary>Comunicado interno com registro de "li e concordo".</summary>
public class Comunicado : Entity
{
    public Guid EmpresaId { get; set; }
    public string Titulo { get; set; } = "";
    public string Texto { get; set; } = "";
    public Guid? LocalEstoqueId { get; set; }      // nulo = todas as lojas
    public string? CriadoPor { get; set; }
    public bool Ativo { get; set; } = true;
}

public class ComunicadoCiencia : Entity
{
    public Guid ComunicadoId { get; set; }
    public Guid UsuarioId { get; set; }
    public string TextoHash { get; set; } = "";
    public string? Ip { get; set; }
}

/// <summary>Pedido de férias feito pela colaboradora; aprovado vira FeriasColaborador + escala.</summary>
public class PedidoFerias : Entity
{
    public Guid EmpresaId { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTime Inicio { get; set; }
    public int Dias { get; set; }
    public int Abono { get; set; }
    public string? Observacao { get; set; }
    public string Status { get; set; } = "Pendente";   // Pendente | Aprovado | Recusado | Cancelado
    public string? RespondidoPor { get; set; }
    public string? Resposta { get; set; }
    public DateTime? RespondidoEm { get; set; }
}

/// <summary>Checklist de desligamento (itens marcados em JSON).</summary>
public class ChecklistDesligamento : Entity
{
    public Guid EmpresaId { get; set; }
    public Guid UsuarioId { get; set; }
    /// <summary>Dia em que pediu demissão ou foi dispensada.</summary>
    public DateTime? DataComunicacao { get; set; }
    /// <summary>Último dia de trabalho (fim do contrato).</summary>
    public DateTime DataSaida { get; set; }
    /// <summary>Trabalhado | Indenizado | NaoCumprido | Dispensado | NaoSeAplica.</summary>
    public string? Aviso { get; set; }
    /// <summary>Print/foto/PDF do pedido de demissão ou da dispensa.</summary>
    public string? Arquivo { get; set; }
    public string? ArquivoNome { get; set; }
    /// <summary>Token do link (sem login) para a pessoa enviar o exame demissional.</summary>
    public string? ExameToken { get; set; }
    public string Motivo { get; set; } = "";
    public string ItensJson { get; set; } = "{}";
    public bool Concluido { get; set; }
}

/// <summary>Acidente de trabalho / de trajeto e a CAT.</summary>
public class AcidenteTrabalho : Entity
{
    public Guid EmpresaId { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTime DataHora { get; set; }
    public string Tipo { get; set; } = "Tipico";   // Tipico | Trajeto | Doenca
    public string Local { get; set; } = "";
    public string Descricao { get; set; } = "";
    public string? ParteCorpo { get; set; }
    public string? Testemunhas { get; set; }
    public bool Afastamento { get; set; }
    public int? DiasAfastamento { get; set; }
    public bool Obito { get; set; }
    public string? CatNumero { get; set; }
    public DateTime? CatEmitidaEm { get; set; }
    public string? Arquivo { get; set; }
    public string? ArquivoNome { get; set; }
}
