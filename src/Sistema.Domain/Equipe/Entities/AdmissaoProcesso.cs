using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>Processo de admissão de uma colaboradora (fluxo padrão, igual ao portal VR):
/// Dados do Colaborador → Exame Admissional → Termos e Responsabilidades → Aprovação → Concluído / Cancelado.
/// A candidata preenche os dados, envia documentos e aceita os termos por um link (Token), sem login.</summary>
public class AdmissaoProcesso : Entity
{
    public const string EtDados = "DadosColaborador", EtExame = "ExameAdmissional", EtTermos = "Termos",
        EtAprovacao = "Aprovacao", EtConcluido = "Concluido", EtCancelado = "Cancelado";
    public static readonly string[] Etapas = [EtDados, EtExame, EtTermos, EtAprovacao, EtConcluido, EtCancelado];

    public Guid EmpresaId { get; private set; }
    public Guid LocalEstoqueId { get; private set; }          // unidade (loja)
    public string Codigo { get; private set; } = null!;       // #55BE5FF4
    public string Token { get; private set; } = null!;        // link da candidata

    // Candidato / vaga (preenchido pelo gestor)
    public string Cpf { get; private set; } = null!;
    public string Nome { get; private set; } = null!;
    public string Celular { get; private set; } = null!;
    public string? Email { get; private set; }
    public string Cargo { get; private set; } = null!;        // "departamento"/função
    public decimal Salario { get; private set; }
    public DateTime DataAdmissao { get; private set; }
    public DateTime DataLimite { get; private set; }
    public string? PeriodoExperiencia { get; private set; }   // ex.: "45+45"
    public bool Comissionado { get; private set; }

    public string Etapa { get; private set; } = EtDados;
    /// <summary>Quem precisa agir agora: "Candidato" ou "Gestor".</summary>
    public string AguardandoQuem { get; private set; } = "Candidato";

    // Dados pessoais (preenchidos pela candidata) — JSON livre
    public string? DadosJson { get; private set; }
    public DateTime? DadosEnviadosEm { get; private set; }

    // Exame admissional
    public DateTime? ExameData { get; private set; }
    public string? ExameLocal { get; private set; }
    public bool? ExameApto { get; private set; }

    // Termos
    public DateTime? TermosAceitosEm { get; private set; }
    public string? TermosHash { get; private set; }
    public string? TermosIp { get; private set; }
    public string? TermosUserAgent { get; private set; }
    public string? OpcaoValeTransporte { get; private set; }  // "Sim"/"Não" + detalhe
    /// <summary>Texto integral (HTML) do contrato e anexos aceitos — prova do que foi mostrado.</summary>
    public string? TermosTexto { get; private set; }

    // Documentação (definida pelo gestor antes de liberar os termos)
    public string? Representante { get; private set; }        // quem assina pela empresa
    public string? PoliticasEntregues { get; private set; }   // itens do Anexo III separados por |
    public bool BancoHoras { get; private set; }               // inclui o Anexo I

    // Conclusão / cancelamento
    public DateTime? FinalizadoEm { get; private set; }
    public string? FinalizadoPor { get; private set; }
    public string? CanceladoPor { get; private set; }         // "Gestor" / "Sistema"
    public string? Motivo { get; private set; }
    public DateTime? ConviteEnviadoEm { get; private set; }

    private AdmissaoProcesso() { }

    public static AdmissaoProcesso Criar(Guid empresaId, Guid lojaId, string cpf, string nome, string celular, string? email,
        string cargo, decimal salario, DateTime dataAdmissao, DateTime? dataLimite, string? experiencia, bool comissionado)
    {
        var p = new AdmissaoProcesso
        {
            EmpresaId = empresaId, Token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")[..16],
        };
        p.Codigo = p.Id.ToString("N")[..8].ToUpperInvariant();
        p.Atualizar(lojaId, cpf, nome, celular, email, cargo, salario, dataAdmissao, dataLimite, experiencia, comissionado);
        return p;
    }

    public void Atualizar(Guid lojaId, string cpf, string nome, string celular, string? email, string cargo, decimal salario,
        DateTime dataAdmissao, DateTime? dataLimite, string? experiencia, bool comissionado)
    {
        LocalEstoqueId = lojaId; Cpf = cpf; Nome = nome.Trim(); Celular = celular; Email = email; Cargo = cargo;
        Salario = salario; DataAdmissao = dataAdmissao.Date;
        DataLimite = (dataLimite ?? DateTime.Today.AddDays(7)).Date;
        PeriodoExperiencia = experiencia; Comissionado = comissionado; Tocar();
    }

    public bool Aberto => Etapa is not (EtConcluido or EtCancelado);

    public void SalvarDados(string json, bool enviar)
    {
        DadosJson = json;
        if (enviar) { DadosEnviadosEm = DateTime.UtcNow; AguardandoQuem = "Gestor"; }
        Tocar();
    }

    /// <summary>RG e nascimento informados pelo gestor: já aparecem no link da candidata, sem marcar os dados como enviados.</summary>
    public void PreencherIdentificacao(string? rg, DateTime? nascimento)
    {
        if (TermosAceitosEm is not null || (string.IsNullOrWhiteSpace(rg) && nascimento is null)) return;
        System.Text.Json.Nodes.JsonObject d;
        try { d = System.Text.Json.Nodes.JsonNode.Parse(DadosJson ?? "{}") as System.Text.Json.Nodes.JsonObject ?? new(); }
        catch (System.Text.Json.JsonException) { return; }   // não apaga o que a candidata preencheu
        if (!string.IsNullOrWhiteSpace(rg)) d["rg"] = rg.Trim();
        if (nascimento is not null) d["dataNascimento"] = nascimento.Value.ToString("yyyy-MM-dd");
        DadosJson = d.ToJsonString();
        Tocar();
    }

    /// <summary>Gestor conferiu os dados/documentos → vai para o exame.</summary>
    public void AvancarPara(string etapa)
    {
        Etapa = etapa;
        AguardandoQuem = etapa switch { EtTermos => "Candidato", _ => "Gestor" };
        if (etapa == EtConcluido) { FinalizadoEm = DateTime.UtcNow; }
        Tocar();
    }

    /// <summary>Devolve para a candidata corrigir (ex.: documento ilegível).</summary>
    public void Devolver(string etapa, string motivo)
    {
        Etapa = etapa; AguardandoQuem = "Candidato"; Motivo = motivo;
        if (etapa == EtDados) DadosEnviadosEm = null;
        Tocar();
    }

    public void DefinirExame(DateTime? data, string? local, bool? apto) { ExameData = data; ExameLocal = local; ExameApto = apto; Tocar(); }

    public void DefinirDocumentacao(string? representante, string? politicas, bool bancoHoras)
    {
        Representante = string.IsNullOrWhiteSpace(representante) ? null : representante.Trim();
        PoliticasEntregues = string.IsNullOrWhiteSpace(politicas) ? null : politicas; BancoHoras = bancoHoras; Tocar();
    }

    public void AceitarTermos(string hash, string texto, string? ip, string? ua, string? valeTransporte)
    {
        TermosAceitosEm = DateTime.UtcNow; TermosHash = hash; TermosTexto = texto; TermosIp = ip; TermosUserAgent = ua;
        OpcaoValeTransporte = valeTransporte; Etapa = EtAprovacao; AguardandoQuem = "Gestor"; Tocar();
    }

    public void Concluir(string por) { Etapa = EtConcluido; FinalizadoEm = DateTime.UtcNow; FinalizadoPor = por; AguardandoQuem = "Ninguem"; Tocar(); }

    public void Cancelar(string por, string? motivo)
    {
        Etapa = EtCancelado; CanceladoPor = por; Motivo = motivo; FinalizadoEm = DateTime.UtcNow; AguardandoQuem = "Ninguem"; Tocar();
    }

    public void MarcarConviteEnviado() { ConviteEnviadoEm = DateTime.UtcNow; Tocar(); }
    private void Tocar() => AtualizadoEm = DateTime.UtcNow;
}

/// <summary>Documento enviado no processo (RG, CPF, comprovante, ASO...). Fica fora do wwwroot (dado sensível).</summary>
public class AdmissaoDocumento : Entity
{
    public Guid ProcessoId { get; private set; }
    public string Tipo { get; private set; } = null!;
    public string NomeOriginal { get; private set; } = null!;
    public string Arquivo { get; private set; } = null!;   // nome no disco
    public string ContentType { get; private set; } = null!;
    public long Tamanho { get; private set; }
    public string EnviadoPor { get; private set; } = null!; // Candidato / Gestor

    private AdmissaoDocumento() { }
    public static AdmissaoDocumento Criar(Guid processoId, string tipo, string nomeOriginal, string arquivo, string contentType, long tamanho, string por)
        => new() { ProcessoId = processoId, Tipo = tipo, NomeOriginal = nomeOriginal, Arquivo = arquivo, ContentType = contentType, Tamanho = tamanho, EnviadoPor = por };
}
