using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>Responsável por uma tarefa na semana (ex.: Abastecimento). InicioSemana = domingo.</summary>
public class EscalaTarefaSemana : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid LocalEstoqueId { get; private set; }
    public DateTime InicioSemana { get; private set; }
    public string Tarefa { get; private set; } = "Abastecimento";
    public Guid UsuarioId { get; private set; }

    private EscalaTarefaSemana() { }

    public static EscalaTarefaSemana Criar(Guid empresaId, Guid localEstoqueId, DateTime inicioSemana, string tarefa, Guid usuarioId)
        => new() { EmpresaId = empresaId, LocalEstoqueId = localEstoqueId, InicioSemana = inicioSemana.Date, Tarefa = tarefa, UsuarioId = usuarioId };

    public void Trocar(Guid usuarioId) { UsuarioId = usuarioId; AtualizadoEm = DateTime.UtcNow; }
}
