using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>Itens marcados de um checklist (ex.: Abastecimento) numa loja num dia.</summary>
public class ChecklistDia : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid LocalEstoqueId { get; private set; }
    public DateTime Data { get; private set; }
    public string Tarefa { get; private set; } = "Abastecimento";
    public string Itens { get; private set; } = "[]";   // JSON array com os textos marcados
    public Guid? UsuarioId { get; private set; }         // quem marcou por último

    private ChecklistDia() { }

    public static ChecklistDia Criar(Guid empresaId, Guid localEstoqueId, DateTime data, string tarefa)
        => new() { EmpresaId = empresaId, LocalEstoqueId = localEstoqueId, Data = data.Date, Tarefa = tarefa };

    public void Marcar(string itensJson, Guid usuarioId) { Itens = itensJson; UsuarioId = usuarioId; AtualizadoEm = DateTime.UtcNow; }
}
