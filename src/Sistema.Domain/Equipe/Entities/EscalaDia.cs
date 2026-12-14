using Sistema.Domain.Shared.Primitives;

namespace Sistema.Domain.Equipe.Entities;

/// <summary>
/// Um dia da escala de trabalho de um colaborador numa loja.
/// Tipo: Trabalho | Folga | Feriado | Falta | Atestado (falta médica, com anexo). Horario em texto livre ("08:00-12:00 / 14:00-18:00").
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
    public string? AtestadoArquivo { get; private set; }      // nome físico em App_Data/atestados
    public string? AtestadoNome { get; private set; }         // nome original do arquivo
    public string? AtestadoContentType { get; private set; }
    public DateTime? AtestadoPrazo { get; private set; }      // UTC: até quando a colaboradora pode enviar; vencido sem anexo vira Falta

    private EscalaDia() { }

    public static EscalaDia Criar(Guid empresaId, Guid localEstoqueId, Guid usuarioId, DateTime data,
        string tipo, string? horario, string? observacao)
        => new()
        {
            EmpresaId = empresaId, LocalEstoqueId = localEstoqueId, UsuarioId = usuarioId,
            Data = data.Date, Tipo = tipo, Horario = horario, Observacao = observacao,
            AtestadoPrazo = tipo == "Atestado" ? DateTime.UtcNow.AddHours(48) : null,
        };

    public void Atualizar(Guid localEstoqueId, string tipo, string? horario, string? observacao)
    {
        if (tipo == "Atestado" && Tipo != "Atestado" && AtestadoArquivo is null) AtestadoPrazo = DateTime.UtcNow.AddHours(48);
        if (tipo != "Atestado") AtestadoPrazo = null;
        LocalEstoqueId = localEstoqueId;
        Tipo = tipo;
        Horario = horario;
        Observacao = observacao;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void AnexarAtestado(string arquivo, string nome, string contentType)
    {
        AtestadoArquivo = arquivo; AtestadoNome = nome; AtestadoContentType = contentType; AtestadoPrazo = null;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void RemoverAtestado()
    {
        AtestadoArquivo = null; AtestadoNome = null; AtestadoContentType = null;
        if (Tipo == "Atestado") AtestadoPrazo = DateTime.UtcNow.AddHours(48);
        AtualizadoEm = DateTime.UtcNow;
    }

    /// <summary>Prazo do atestado venceu sem anexo: passa a contar como falta.</summary>
    public void ConverterEmFalta()
    {
        Tipo = "Falta";
        AtestadoPrazo = null;
        var nota = "atestado não enviado em 48h";
        Observacao = string.IsNullOrWhiteSpace(Observacao) ? nota : $"{Observacao} · {nota}";
        if (Observacao.Length > 120) Observacao = Observacao[..120];
        AtualizadoEm = DateTime.UtcNow;
    }
}
