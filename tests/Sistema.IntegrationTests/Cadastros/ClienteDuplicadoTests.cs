using Microsoft.Extensions.DependencyInjection;
using Sistema.Domain.Cadastros.Entities;
using Sistema.Domain.Cadastros.Interfaces;
using Sistema.Infrastructure.Data;
using Sistema.IntegrationTests.Infrastructure;
using Xunit;

namespace Sistema.IntegrationTests.Cadastros;

public class ClienteDuplicadoTests
{
    private static readonly DateTime Nasc = new(1980, 5, 10);
    private static Cliente Maria(DateTime? nasc) =>
        Cliente.Criar(Guid.NewGuid(), "Míriam Souza", TipoPessoa.Fisica, telefone: "(18) 99999-1234", dataNascimento: nasc);

    [Theory]
    [InlineData("(18) 99999-1234", "1899991234")]
    [InlineData("5518999991234", "1899991234")]
    [InlineData("018999991234", "1899991234")]
    [InlineData("1899991234", "1899991234")]
    [InlineData("999991234", null)]
    [InlineData(null, null)]
    public void Chave_ignora_mascara_55_e_nono_digito(string? tel, string? chave)
        => Assert.Equal(chave, Cliente.ChaveTelefone(tel));

    [Fact]
    public void Mesmo_telefone_e_nascimento_e_duplicado_mesmo_com_nome_diferente()
        => Assert.True(Maria(Nasc).EhMesmaPessoa("M. Souza", "18999991234", null, Nasc));

    [Fact]
    public void Familiar_com_outro_nascimento_no_mesmo_telefone_pode_cadastrar()
        => Assert.False(Maria(Nasc).EhMesmaPessoa("Míriam Souza", "18999991234", null, Nasc.AddYears(20)));

    [Fact]
    public void Sem_nascimento_decide_pelo_primeiro_nome()
    {
        Assert.True(Maria(null).EhMesmaPessoa("Mirian Bernardes", null, "18999991234", Nasc));
        Assert.False(Maria(Nasc).EhMesmaPessoa("Paulo", "18999991234", null, null));
    }

    [Fact]
    public void Outro_telefone_nao_e_duplicado()
        => Assert.False(Maria(Nasc).EhMesmaPessoa("Míriam Souza", "18999994321", null, Nasc));

    [Fact]
    public async Task Repositorio_acha_por_telefone_ou_cpf_e_ignora_inativo_e_o_proprio()
    {
        var sp = TestServiceProvider.Criar();
        var db = sp.GetRequiredService<SistemaDbContext>();
        var repo = sp.GetRequiredService<IClienteRepository>();
        var emp = Guid.NewGuid();
        var c = Cliente.Criar(emp, "Ana Lima", TipoPessoa.Fisica, "111.444.777-35", telefone: "(18) 99999-1234", dataNascimento: Nasc);
        db.Clientes.Add(c);
        await db.SaveChangesAsync();

        Assert.Equal(c.Id, (await repo.ObterDuplicadoAsync(emp, "Ana", null, "18999991234", null, Nasc))?.Id);
        Assert.Equal(c.Id, (await repo.ObterDuplicadoAsync(emp, "Outro", "11144477735", null, null, null))?.Id);
        Assert.Null(await repo.ObterDuplicadoAsync(emp, "Ana", null, "18999991234", null, Nasc, c.Id));
        Assert.Null(await repo.ObterDuplicadoAsync(Guid.NewGuid(), "Ana", null, "18999991234", null, Nasc));

        c.Desativar();
        await db.SaveChangesAsync();
        Assert.Null(await repo.ObterDuplicadoAsync(emp, "Ana", null, "18999991234", null, Nasc));
    }
}
