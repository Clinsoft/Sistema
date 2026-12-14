using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>Medida disciplinar aplicada ao colaborador (verbal, escrita ou suspensão).</summary>
public class Advertencia : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public DateTime Data { get; private set; }            // data da aplicação
    public DateTime? DataFato { get; private set; }       // quando aconteceu o fato
    public string Tipo { get; private set; } = "Escrita"; // Verbal | Escrita | Suspensao
    public int DiasSuspensao { get; private set; }
    public string Motivo { get; private set; } = "";      // categoria (Atraso, Falta injustificada…)
    public string Descricao { get; private set; } = "";   // relato do fato
    public string? Testemunhas { get; private set; }
    public string? AplicadaPor { get; private set; }
    public bool RecusouAssinar { get; private set; }
    public string? ArquivoAssinado { get; private set; }
    public string? ArquivoNome { get; private set; }
    public string? ArquivoContentType { get; private set; }

    private Advertencia() { }

    public static Advertencia Criar(Guid empresaId, Guid usuarioId, DateTime data, DateTime? dataFato, string tipo, int diasSuspensao,
        string motivo, string descricao, string? testemunhas, string? aplicadaPor) => new()
    {
        EmpresaId = empresaId, UsuarioId = usuarioId, Data = data.Date, DataFato = dataFato?.Date, Tipo = tipo,
        DiasSuspensao = tipo == "Suspensao" ? diasSuspensao : 0, Motivo = motivo, Descricao = descricao,
        Testemunhas = testemunhas, AplicadaPor = aplicadaPor,
    };

    public void Atualizar(DateTime data, DateTime? dataFato, string tipo, int diasSuspensao, string motivo, string descricao,
        string? testemunhas, bool recusouAssinar)
    {
        Data = data.Date; DataFato = dataFato?.Date; Tipo = tipo; DiasSuspensao = tipo == "Suspensao" ? diasSuspensao : 0;
        Motivo = motivo; Descricao = descricao; Testemunhas = testemunhas; RecusouAssinar = recusouAssinar;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void AnexarAssinada(string arquivo, string nome, string contentType)
    { ArquivoAssinado = arquivo; ArquivoNome = nome; ArquivoContentType = contentType; AtualizadoEm = DateTime.UtcNow; }
}
