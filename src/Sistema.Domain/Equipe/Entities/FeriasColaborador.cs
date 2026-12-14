using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>Férias concedidas (gozadas e/ou abono pecuniário) de um período aquisitivo do colaborador.</summary>
public class FeriasColaborador : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public DateTime AquisitivoInicio { get; private set; }   // início do período aquisitivo a que se referem
    public DateTime Inicio { get; private set; }             // 1º dia de férias
    public int Dias { get; private set; }                    // dias de descanso
    public int Abono { get; private set; }                   // dias vendidos (abono pecuniário, até 10)
    public string? Observacao { get; private set; }

    private FeriasColaborador() { }

    public static FeriasColaborador Criar(Guid empresaId, Guid usuarioId, DateTime aquisitivoInicio, DateTime inicio,
        int dias, int abono, string? observacao) => new()
    {
        EmpresaId = empresaId, UsuarioId = usuarioId, AquisitivoInicio = aquisitivoInicio.Date, Inicio = inicio.Date,
        Dias = dias, Abono = abono, Observacao = observacao,
    };
}
