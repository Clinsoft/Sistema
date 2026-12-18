using FluentAssertions;
using Sistema.Domain.Cadastros.Entities;
using Xunit;

namespace Sistema.UnitTests.Application.Auth;

public class SenhaInicialTests
{
    private static Usuario Novo(string? cpf = "123.456.789-09")
        => Usuario.CriarColaborador(Guid.NewGuid(), "Pessoa Teste", cpf);

    [Theory]
    [InlineData("123.456.789-09", "123456")]
    [InlineData("98765432100", "987654")]
    [InlineData("123", null)]
    [InlineData(null, null)]
    public void SenhaPadrao_usa_os_6_primeiros_numeros_do_cpf(string? cpf, string? esperado)
        => Novo(cpf).SenhaPadrao().Should().Be(esperado);

    [Theory]
    [InlineData("2026-11-30", "123456", false)]  // atendente atual com senha do CPF: não troca
    [InlineData("2026-12-17", "123456", false)]
    [InlineData("2026-12-18", "123456", true)]   // cadastro novo com senha do CPF: troca
    [InlineData("2026-12-18", "girassol26", false)]
    public void DeveTrocarSenha_so_para_cadastros_novos(string criado, string senha, bool esperado)
    {
        var u = Novo();
        typeof(Usuario).GetProperty("CriadoEm")!.SetValue(u, DateTime.Parse(criado));
        u.DeveTrocarSenha(senha).Should().Be(esperado);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc12")]
    [InlineData("123456")]      // a própria inicial
    [InlineData("456789")]      // outro trecho do CPF
    [InlineData("12345678909")] // CPF inteiro
    [InlineData("123.456")]     // CPF com pontuação
    [InlineData("a123456")]     // CPF com uma letra
    [InlineData("111111")]
    [InlineData("654321")]
    public void ErroNovaSenha_recusa(string senha) => Novo().ErroNovaSenha(senha).Should().NotBeNull();

    [Theory]
    [InlineData("girassol26")]
    [InlineData("Casa@2026")]
    [InlineData("482915")]
    public void ErroNovaSenha_aceita(string senha) => Novo().ErroNovaSenha(senha).Should().BeNull();
}
