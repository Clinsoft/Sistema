using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>
/// Um dia da escala de trabalho de um colaborador numa loja.
/// Tipo: Trabalho | Folga | Feriado. Horario em texto livre ("08:00-12:00 / 14:00-18:00").
/// </summary>
public class EscalaDia : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid LocalEstoqueId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public DateTime Data { get; private set; }
    public string Tipo { get; private set; } = "Trabalho";
    public string? Horario { get; private set; }
    public string? Observacao { get; private set; }   // ex.: "pausa 10h30–10h45", "almoço 11h–13h"

    private EscalaDia() { }

    public static EscalaDia Criar(Guid empresaId, Guid localEstoqueId, Guid usuarioId, DateTime data,
        string tipo, string? horario, string? observacao)
        => new()
        {
            EmpresaId = empresaId, LocalEstoqueId = localEstoqueId, UsuarioId = usuarioId,
            Data = data.Date, Tipo = tipo, Horario = horario, Observacao = observacao,
        };

    public void Atualizar(Guid localEstoqueId, string tipo, string? horario, string? observacao)
    {
        LocalEstoqueId = localEstoqueId;
        Tipo = tipo;
        Horario = horario;
        Observacao = observacao;
        AtualizadoEm = DateTime.UtcNow;
    }
}
