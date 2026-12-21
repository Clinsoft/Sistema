using System.Text.Json;
using Sistema.Domain.Equipe.Entities;
using Xunit;

namespace Sistema.IntegrationTests.Equipe;

/// <summary>RG e nascimento para o pedido de exame (admissional/demissional).</summary>
public class PedidoExameTests
{
    private static AdmissaoProcesso Novo() => AdmissaoProcesso.Criar(Guid.NewGuid(), Guid.NewGuid(), "00000000000", "Pessoa Teste", "18999999999", null,
        "Atendente", 2000, new DateTime(2027, 1, 4), null, "45+45", false);
    private static string? Campo(AdmissaoProcesso p, string k) =>
        JsonDocument.Parse(p.DadosJson!).RootElement.TryGetProperty(k, out var v) ? v.GetString() : null;

    [Fact]
    public void Cadastro_inicial_guarda_rg_e_nascimento_sem_marcar_como_enviado()
    {
        var p = Novo(); p.PreencherIdentificacao(" 12.345.678-9 ", new DateTime(2003, 2, 14));
        Assert.Equal("12.345.678-9", Campo(p, "rg")); Assert.Equal("2003-02-14", Campo(p, "dataNascimento"));
        Assert.Null(p.DadosEnviadosEm); Assert.Equal("Candidato", p.AguardandoQuem);
    }

    [Fact]
    public void Editar_mantem_o_que_a_candidata_preencheu()
    {
        var p = Novo(); p.SalvarDados("{\"rg\":\"1\",\"nomeMae\":\"Mãe Ç\",\"dependentes\":[]}", true);
        p.PreencherIdentificacao(null, null); Assert.Equal("1", Campo(p, "rg"));
        p.PreencherIdentificacao("2", null);
        Assert.Equal("2", Campo(p, "rg")); Assert.Equal("Mãe Ç", Campo(p, "nomeMae"));
    }

    [Fact]
    public void Depois_do_aceite_nao_muda_os_dados()
    {
        var p = Novo(); p.SalvarDados("{\"rg\":\"1\"}", true); p.AceitarTermos("h", "t", null, null, null);
        p.PreencherIdentificacao("2", null); Assert.Equal("1", Campo(p, "rg"));
    }

    [Fact]
    public void Ficha_vazio_nao_apaga()
    {
        var f = FichaColaborador.Criar(Guid.NewGuid(), Guid.NewGuid());
        f.Identificar("9", new DateTime(2000, 1, 2)); f.Identificar("", null);
        Assert.Equal("9", f.Rg); Assert.Equal(new DateTime(2000, 1, 2), f.DataNascimento);
    }
}
