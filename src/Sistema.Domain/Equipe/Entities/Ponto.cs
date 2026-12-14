using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>Computador da loja autorizado a registrar ponto (o navegador guarda o token).</summary>
public class TerminalPonto : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid LocalEstoqueId { get; private set; }
    public string Nome { get; private set; } = "";
    public string TokenHash { get; private set; } = "";
    public bool Ativo { get; private set; } = true;
    public string? AutorizadoPor { get; private set; }

    private TerminalPonto() { }

    public static TerminalPonto Criar(Guid empresaId, Guid loja, string nome, string tokenHash, string? autorizadoPor) => new()
    { EmpresaId = empresaId, LocalEstoqueId = loja, Nome = nome, TokenHash = tokenHash, AutorizadoPor = autorizadoPor };

    public void Desativar() { Ativo = false; AtualizadoEm = DateTime.UtcNow; }
}

/// <summary>Marcação de ponto ORIGINAL — nunca é alterada nem apagada. Correções são feitas por AjustePonto.</summary>
public class MarcacaoPonto : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public Guid LocalEstoqueId { get; private set; }
    public Guid TerminalId { get; private set; }
    public DateTime DataHoraUtc { get; private set; }      // hora do servidor
    public DateTime Data { get; private set; }             // dia (horário de Brasília)
    public string Foto { get; private set; } = "";         // arquivo
    public string FotoHash { get; private set; } = "";
    public string Hash { get; private set; } = "";         // encadeado com a marcação anterior (qualquer alteração quebra a corrente)
    public string Codigo { get; private set; } = "";       // comprovante
    public string? Ip { get; private set; }

    private MarcacaoPonto() { }

    public static MarcacaoPonto Criar(Guid empresaId, Guid usuarioId, Guid loja, Guid terminalId, DateTime utc, DateTime dataLocal,
        string foto, string fotoHash, string hash, string? ip) => new()
    {
        EmpresaId = empresaId, UsuarioId = usuarioId, LocalEstoqueId = loja, TerminalId = terminalId, DataHoraUtc = utc, Data = dataLocal.Date,
        Foto = foto, FotoHash = fotoHash, Hash = hash, Codigo = hash[..10].ToUpperInvariant(), Ip = ip, CriadoEm = utc,
    };
}

/// <summary>Ajuste de ponto: incluir marcação esquecida ou desconsiderar uma marcação. Precisa da aprovação da outra parte.</summary>
public class AjustePonto : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public DateTime Data { get; private set; }
    public string Tipo { get; private set; } = "Incluir";   // Incluir | Desconsiderar
    public DateTime? HoraLocal { get; private set; }        // Incluir: data+hora (Brasília)
    public Guid? MarcacaoId { get; private set; }           // Desconsiderar
    public string Justificativa { get; private set; } = "";
    public string SolicitadoPor { get; private set; } = "Gestor";   // Gestor | Colaboradora
    public string? SolicitanteNome { get; private set; }
    public string Status { get; private set; } = "Pendente";        // Pendente | Aprovado | Recusado
    public string? RespondidoPor { get; private set; }
    public DateTime? RespondidoEm { get; private set; }
    public string? Ip { get; private set; }

    private AjustePonto() { }

    public static AjustePonto Criar(Guid empresaId, Guid usuarioId, DateTime data, string tipo, DateTime? horaLocal, Guid? marcacaoId,
        string justificativa, string solicitadoPor, string? solicitanteNome) => new()
    {
        EmpresaId = empresaId, UsuarioId = usuarioId, Data = data.Date, Tipo = tipo, HoraLocal = horaLocal, MarcacaoId = marcacaoId,
        Justificativa = justificativa, SolicitadoPor = solicitadoPor, SolicitanteNome = solicitanteNome,
    };

    public void Responder(bool aprovado, string quem, string? ip)
    { Status = aprovado ? "Aprovado" : "Recusado"; RespondidoPor = quem; RespondidoEm = DateTime.UtcNow; Ip = ip; AtualizadoEm = DateTime.UtcNow; }
}

/// <summary>Conferência do espelho do mês pela colaboradora (aceite ou discordância), com o hash do conteúdo conferido.</summary>
public class EspelhoPontoAceite : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public int Ano { get; private set; }
    public int Mes { get; private set; }
    public bool Concordou { get; private set; }
    public string? Comentario { get; private set; }
    public string ConteudoHash { get; private set; } = "";
    public string ConteudoTexto { get; private set; } = "";
    public string? Ip { get; private set; }
    public string? UserAgent { get; private set; }

    private EspelhoPontoAceite() { }

    public static EspelhoPontoAceite Criar(Guid empresaId, Guid usuarioId, int ano, int mes, bool concordou, string? comentario,
        string hash, string texto, string? ip, string? ua) => new()
    {
        EmpresaId = empresaId, UsuarioId = usuarioId, Ano = ano, Mes = mes, Concordou = concordou, Comentario = comentario,
        ConteudoHash = hash, ConteudoTexto = texto, Ip = ip, UserAgent = ua,
    };
}

/// <summary>PIN de ponto da colaboradora (hash).</summary>
public class PinPonto : Entity
{
    public Guid EmpresaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public string PinHash { get; private set; } = "";
    public int Tentativas { get; private set; }
    public DateTime? BloqueadoAte { get; private set; }

    private PinPonto() { }

    public static PinPonto Criar(Guid empresaId, Guid usuarioId, string pinHash) => new() { EmpresaId = empresaId, UsuarioId = usuarioId, PinHash = pinHash };
    public void Trocar(string pinHash) { PinHash = pinHash; Tentativas = 0; BloqueadoAte = null; AtualizadoEm = DateTime.UtcNow; }
    public void Errou() { Tentativas++; if (Tentativas >= 5) { BloqueadoAte = DateTime.UtcNow.AddMinutes(15); Tentativas = 0; } }
    public void Acertou() { Tentativas = 0; BloqueadoAte = null; }
}
