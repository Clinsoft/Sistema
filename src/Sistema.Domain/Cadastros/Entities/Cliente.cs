using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Cadastros.Entities;

public class Cliente : Entity
{
    public Guid EmpresaId { get; private set; }
    public string Nome { get; private set; } = null!;
    public string? CpfCnpj { get; private set; }
    public TipoPessoa TipoPessoa { get; private set; }
    public string? Email { get; private set; }
    public string? Telefone { get; private set; }
    public string? Celular { get; private set; }
    public DateTime? DataNascimento { get; private set; }
    public string? Logradouro { get; private set; }
    public string? Numero { get; private set; }
    public string? Complemento { get; private set; }
    public string? Bairro { get; private set; }
    public string? Cidade { get; private set; }
    public string? Uf { get; private set; }
    public string? Cep { get; private set; }
    public string? Classificacao { get; private set; }
    public string? Observacao { get; private set; }
    public decimal LimiteCredito { get; private set; }
    public bool Ativo { get; private set; } = true;
    public int PontosFidelidade { get; private set; }
    public Guid? LocalEstoqueId { get; private set; }   // loja onde o cliente foi cadastrado/atendido

    private Cliente() { }

    // Conectores de nomes próprios que ficam em minúsculo (exceto quando são a 1ª palavra).
    private static readonly HashSet<string> ConectoresMinusculos = new(StringComparer.OrdinalIgnoreCase)
    { "de", "da", "do", "das", "dos", "e", "di", "du", "del", "della", "dello", "la", "le", "van", "von", "y" };

    /// <summary>Normaliza o nome para "regra de nome": cada palavra com inicial maiúscula
    /// e o resto minúsculo, mantendo conectores (de, da, do, dos, das, e...) em minúsculo
    /// e capitalizando após hífen/apóstrofo (ex.: "ANA de souza" → "Ana de Souza",
    /// "maria-clara d'avila" → "Maria-Clara D'Avila"). Independe de como foi digitado.</summary>
    public static string NormalizarNome(string? nome)
    {
        if (string.IsNullOrWhiteSpace(nome)) return string.Empty;
        var palavras = nome.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < palavras.Length; i++)
        {
            var lower = palavras[i].ToLowerInvariant();
            palavras[i] = i > 0 && ConectoresMinusculos.Contains(lower)
                ? lower
                : CapitalizarPalavra(lower);
        }
        return string.Join(' ', palavras);
    }

    private static string CapitalizarPalavra(string lower)
    {
        var arr = lower.ToCharArray();
        var capitalizarProxima = true;
        for (var i = 0; i < arr.Length; i++)
        {
            if (capitalizarProxima && char.IsLetter(arr[i]))
            {
                arr[i] = char.ToUpperInvariant(arr[i]);
                capitalizarProxima = false;
            }
            else if (arr[i] is '-' or '\'' or '’')
            {
                capitalizarProxima = true;
            }
        }
        return new string(arr);
    }

    public static Cliente Criar(Guid empresaId, string nome, TipoPessoa tipoPessoa,
        string? cpfCnpj = null, string? email = null, string? telefone = null,
        string? celular = null, DateTime? dataNascimento = null, Guid? localEstoqueId = null)
        => new()
        {
            EmpresaId = empresaId,
            Nome = NormalizarNome(nome),
            TipoPessoa = tipoPessoa,
            CpfCnpj = cpfCnpj,
            Email = email,
            Telefone = telefone,
            Celular = celular,
            DataNascimento = dataNascimento,
            LocalEstoqueId = localEstoqueId
        };

    /// <summary>Define/atualiza a loja (unidade) do cliente. Só grava se ainda não tiver.</summary>
    public void DefinirLoja(Guid? localEstoqueId)
    {
        if (localEstoqueId.HasValue && LocalEstoqueId is null)
            LocalEstoqueId = localEstoqueId;
    }

    /// <summary>Altera a loja do cliente (correção manual — sobrescreve).</summary>
    public void AlterarLoja(Guid? localEstoqueId) => LocalEstoqueId = localEstoqueId;

    public void AdicionarEndereco(string logradouro, string numero, string bairro,
        string cidade, string uf, string cep, string? complemento = null)
    {
        Logradouro = logradouro; Numero = numero; Bairro = bairro;
        Cidade = cidade; Uf = uf; Cep = cep; Complemento = complemento;
    }

    public void AtualizarDados(string nome, string? email, string? telefone, string? celular,
        string? logradouro, string? numero, string? complemento, string? bairro,
        string? cidade, string? uf, string? cep, decimal limiteCredito, string? classificacao,
        DateTime? dataNascimento = null, string? cpfCnpj = null)
    {
        Nome = NormalizarNome(nome); Email = email; Telefone = telefone; Celular = celular;
        Logradouro = logradouro; Numero = numero; Complemento = complemento;
        Bairro = bairro; Cidade = cidade; Uf = uf; Cep = cep;
        LimiteCredito = limiteCredito; Classificacao = classificacao;
        DataNascimento = dataNascimento; CpfCnpj = cpfCnpj;
    }

    /// <summary>Reaplica a regra de nome ao nome atual (usado no backfill). Retorna true se mudou.</summary>
    public bool NormalizarNomeAtual()
    {
        var novo = NormalizarNome(Nome);
        if (novo == Nome) return false;
        Nome = novo;
        return true;
    }

    /// <summary>Telefone reduzido a DDD + 8 últimos dígitos: ignora máscara, "55", zero à frente e o 9º dígito.
    /// Null quando não dá para identificar (sem DDD ou com dígitos a mais).</summary>
    public static string? ChaveTelefone(string? telefone)
    {
        var d = new string((telefone ?? "").Where(char.IsAsciiDigit).ToArray());
        if (d.Length >= 12 && d.StartsWith("55")) d = d[2..];
        else if (d.StartsWith('0')) d = d[1..];
        return d.Length is 10 or 11 ? d[..2] + d[^8..] : null;
    }

    /// <summary>Mesma pessoa = mesmo telefone + mesma data de nascimento. Se faltar a data em um dos
    /// lados, vale o começo do primeiro nome. Datas diferentes = familiares que dividem o telefone.</summary>
    public bool EhMesmaPessoa(string? nome, string? telefone, string? celular, DateTime? nascimento)
    {
        var minhas = new[] { ChaveTelefone(Telefone), ChaveTelefone(Celular) };
        var outras = new[] { ChaveTelefone(telefone), ChaveTelefone(celular) };
        if (!minhas.Any(k => k is not null && outras.Contains(k))) return false;
        if (DataNascimento.HasValue && nascimento.HasValue)
            return DataNascimento.Value.Date == nascimento.Value.Date;
        var inicio = InicioDoNome(Nome);
        return inicio.Length > 0 && inicio == InicioDoNome(nome);
    }

    private static string InicioDoNome(string? nome)
    {
        var letras = (nome ?? "").Trim().Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => char.IsLetter(c) || c == ' ').ToArray();
        var primeiro = new string(letras).Split(' ')[0].ToLowerInvariant();
        return primeiro.Length > 3 ? primeiro[..3] : primeiro;
    }

    public void AdicionarPontos(int pontos) => PontosFidelidade += pontos;
    public void RetirarPontos(int pontos) => PontosFidelidade = Math.Max(0, PontosFidelidade - pontos);
    public void Desativar() => Ativo = false;
    public void Reativar() => Ativo = true;
}

public enum TipoPessoa { Fisica, Juridica }
