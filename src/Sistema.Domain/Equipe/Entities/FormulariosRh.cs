using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>Documento da empresa (PGR, PCMSO, Regulamento interno…) com validade e arquivo/texto.</summary>
public class DocumentoEmpresa : Entity
{
    public Guid EmpresaId { get; private set; }
    public string Tipo { get; private set; } = "";      // PGR | PCMSO | Regulamento | Outro
    public string Titulo { get; private set; } = "";
    public DateTime Data { get; private set; }
    public DateTime? Validade { get; private set; }
    public string? Responsavel { get; private set; }     // clínica / engenheiro / médico
    public string? Texto { get; private set; }           // conteúdo (regulamento)
    public string? Arquivo { get; private set; }
    public string? ArquivoNome { get; private set; }
    public string? ArquivoContentType { get; private set; }

    private DocumentoEmpresa() { }

    public static DocumentoEmpresa Criar(Guid empresaId, string tipo) => new() { EmpresaId = empresaId, Tipo = tipo };

    public void Atualizar(string titulo, DateTime data, DateTime? validade, string? responsavel, string? texto)
    { Titulo = titulo; Data = data.Date; Validade = validade?.Date; Responsavel = responsavel; Texto = texto; AtualizadoEm = DateTime.UtcNow; }

    public void Anexar(string arquivo, string nome, string contentType)
    { Arquivo = arquivo; ArquivoNome = nome; ArquivoContentType = contentType; AtualizadoEm = DateTime.UtcNow; }
}

/// <summary>Formulário de RH respondido: avaliação de experiência, entrevista de desligamento ou resposta de clima (anônima).</summary>
public class FormularioRh : Entity
{
    public Guid EmpresaId { get; private set; }
    public string Tipo { get; private set; } = "";      // Experiencia | Saida | Clima
    public Guid? UsuarioId { get; private set; }         // null no clima (anônimo)
    public Guid? PesquisaId { get; private set; }        // clima
    public Guid? LocalEstoqueId { get; private set; }    // clima: loja (para recorte), sem identificar a pessoa
    public string? Referencia { get; private set; }      // Experiencia: "45" | "90"
    public string RespostasJson { get; private set; } = "{}";
    public decimal? Media { get; private set; }
    public string? Decisao { get; private set; }         // Prorrogar | Efetivar | Encerrar / motivo de saída
    public string? Comentario { get; private set; }
    public string? PreenchidoPor { get; private set; }
    public DateTime Data { get; private set; }

    private FormularioRh() { }

    public static FormularioRh Criar(Guid empresaId, string tipo, Guid? usuarioId, Guid? pesquisaId, Guid? loja, string? referencia,
        string respostasJson, decimal? media, string? decisao, string? comentario, string? preenchidoPor, DateTime data) => new()
    {
        EmpresaId = empresaId, Tipo = tipo, UsuarioId = usuarioId, PesquisaId = pesquisaId, LocalEstoqueId = loja, Referencia = referencia,
        RespostasJson = respostasJson, Media = media, Decisao = decisao, Comentario = comentario, PreenchidoPor = preenchidoPor, Data = data.Date,
        // clima: sem horário real (não dá para cruzar com a participação)
        CriadoEm = tipo == "Clima" ? data.Date : DateTime.UtcNow,
    };

    public void Atualizar(string respostasJson, decimal? media, string? decisao, string? comentario, DateTime data)
    { RespostasJson = respostasJson; Media = media; Decisao = decisao; Comentario = comentario; Data = data.Date; AtualizadoEm = DateTime.UtcNow; }
}

/// <summary>Pesquisa de clima (período aberto para as colaboradoras responderem, anonimamente).</summary>
public class PesquisaClima : Entity
{
    public Guid EmpresaId { get; private set; }
    public string Titulo { get; private set; } = "";
    public DateTime Inicio { get; private set; }
    public DateTime Fim { get; private set; }

    private PesquisaClima() { }

    public static PesquisaClima Criar(Guid empresaId, string titulo, DateTime inicio, DateTime fim) => new()
    { EmpresaId = empresaId, Titulo = titulo, Inicio = inicio.Date, Fim = fim.Date };

    public void Encerrar(DateTime hoje) { Fim = hoje.Date.AddDays(-1); AtualizadoEm = DateTime.UtcNow; }
}

/// <summary>Quem já respondeu a pesquisa (separado da resposta para manter o anonimato).</summary>
public class ClimaParticipacao : Entity
{
    public Guid PesquisaId { get; private set; }
    public Guid UsuarioId { get; private set; }

    private ClimaParticipacao() { }

    public static ClimaParticipacao Criar(Guid pesquisaId, Guid usuarioId, DateTime inicioPesquisa) =>
        new() { PesquisaId = pesquisaId, UsuarioId = usuarioId, CriadoEm = inicioPesquisa.Date };
}
