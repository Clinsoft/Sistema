using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>Ciência/aceite do colaborador da escala de um mês. Hash = "versão" da escala no momento do aceite:
/// se a escala mudar depois, o hash muda e o aceite precisa ser renovado.</summary>
public class EscalaAceite : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public int Ano { get; private set; }
    public int Mes { get; private set; }
    public string Hash { get; private set; } = null!;
    public string Resumo { get; private set; } = null!;   // texto da escala aceita (prova do que foi mostrado)
    public string? Ip { get; private set; }
    public string? UserAgent { get; private set; }

    private EscalaAceite() { }

    public static EscalaAceite Criar(Guid empresaId, Guid usuarioId, int ano, int mes, string hash, string resumo, string? ip, string? ua)
        => new() { EmpresaId = empresaId, UsuarioId = usuarioId, Ano = ano, Mes = mes, Hash = hash, Resumo = resumo, Ip = ip, UserAgent = ua };
}
