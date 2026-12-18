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
