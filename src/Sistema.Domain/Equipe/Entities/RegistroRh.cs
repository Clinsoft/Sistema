using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>Item da pasta da colaboradora: exame (ASO), documento, entrega (uniforme/EPI) ou treinamento.</summary>
public class RegistroRh : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public string Tipo { get; private set; } = "";        // ASO | Documento | Entrega | Treinamento
    public string Subtipo { get; private set; } = "";     // Admissional, Periódico… / Contrato… / Uniforme, EPI / nome do treinamento
    public DateTime Data { get; private set; }
    public DateTime? Validade { get; private set; }
    public string? Descricao { get; private set; }        // itens entregues, resultado, observações
    public string? Arquivo { get; private set; }
    public string? ArquivoNome { get; private set; }
    public string? ArquivoContentType { get; private set; }

    private RegistroRh() { }

    public static RegistroRh Criar(Guid empresaId, Guid usuarioId, string tipo, string subtipo, DateTime data, DateTime? validade,
        string? descricao) => new()
    {
        EmpresaId = empresaId, UsuarioId = usuarioId, Tipo = tipo, Subtipo = subtipo, Data = data.Date,
        Validade = validade?.Date, Descricao = descricao,
    };

    public void Atualizar(string subtipo, DateTime data, DateTime? validade, string? descricao)
    { Subtipo = subtipo; Data = data.Date; Validade = validade?.Date; Descricao = descricao; AtualizadoEm = DateTime.UtcNow; }

    public void Anexar(string arquivo, string nome, string contentType)
    { Arquivo = arquivo; ArquivoNome = nome; ArquivoContentType = contentType; AtualizadoEm = DateTime.UtcNow; }
}

/// <summary>Dados de RH complementares do colaborador (nascimento, vale-transporte).</summary>
public class FichaColaborador : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public DateTime? DataNascimento { get; private set; }
    public string? Rg { get; private set; }
    public bool UsaValeTransporte { get; private set; }
    public decimal ValeTransporteDia { get; private set; }   // custo diário (ida + volta)
    /// <summary>Quando o gestor tirou a pessoa do aviso "desativadas sem checklist".</summary>
    public DateTime? ChecklistDispensadoEm { get; private set; }

    private FichaColaborador() { }

    public static FichaColaborador Criar(Guid empresaId, Guid usuarioId) => new() { EmpresaId = empresaId, UsuarioId = usuarioId };

    public void DispensarChecklist() { ChecklistDispensadoEm = DateTime.UtcNow; AtualizadoEm = DateTime.UtcNow; }

    /// <summary>Completa RG/nascimento sem apagar o que já existe (vazio não sobrescreve).</summary>
    public void Identificar(string? rg, DateTime? nascimento)
    {
        if (!string.IsNullOrWhiteSpace(rg)) Rg = rg.Trim();
        if (nascimento is not null) DataNascimento = nascimento.Value.Date;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void Atualizar(DateTime? nascimento, bool usaVt, decimal vtDia)
    { DataNascimento = nascimento?.Date; UsaValeTransporte = usaVt; ValeTransporteDia = usaVt ? vtDia : 0; AtualizadoEm = DateTime.UtcNow; }
}
