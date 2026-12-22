using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Cadastros.Entities;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Equipe;
using Xunit;

namespace Sistema.IntegrationTests.Equipe;

/// <summary>Convenção coletiva: ninguém trabalha dois domingos seguidos.</summary>
public class GeradorEscalaDomingoTests
{
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task Ninguem_trabalha_dois_domingos_seguidos(int pessoas)
    {
        var empresa = Guid.NewGuid(); var loja = Guid.NewGuid();
        await using var db = new SistemaDbContext(new DbContextOptionsBuilder<SistemaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var ids = new List<Guid>();
        for (var i = 0; i < pessoas; i++)
        {
            var u = Usuario.CriarColaborador(empresa, $"Pessoa {i}");
            u.ConcederAcesso($"p{i}@teste.com", "x", "Atendente"); u.DefinirUnidade(loja);
            db.Usuarios.Add(u); ids.Add(u.Id);
        }
        // domingo anterior (31/01/2027): as duas primeiras trabalharam
        var ant = new DateTime(2027, 1, 31);
        for (var i = 0; i < pessoas; i++)
            db.EscalasDia.Add(EscalaDia.Criar(empresa, loja, ids[i], ant, i < 2 ? "Trabalho" : "Folga", i < 2 ? "8h–14h" : null, null));
        await db.SaveChangesAsync();

        var ini = new DateTime(2027, 2, 1); var fim = new DateTime(2027, 3, 31);
        var r = await new GeradorEscalaService(db).GerarAsync(empresa, loja, ini, fim);

        var dias = await db.EscalasDia.Where(e => e.Tipo == "Trabalho").ToListAsync();
        var chaves = dias.Select(d => (d.UsuarioId, d.Data)).ToHashSet();
        Assert.DoesNotContain(dias, d => d.Data.DayOfWeek == DayOfWeek.Sunday && chaves.Contains((d.UsuarioId, d.Data.AddDays(7))));
        for (var d = ini; d <= fim; d = d.AddDays(1))
        {
            var n = dias.Count(x => x.Data == d);
            if (d.DayOfWeek != DayOfWeek.Sunday) Assert.True(n >= 2, $"{d:dd/MM}: {n}");
            else if (pessoas == 3) Assert.InRange(n, 1, 2);
            else Assert.Equal(2, n);
            // quem fechou às 21h não entra às 8h no dia seguinte
            foreach (var f in dias.Where(x => x.Data == d && x.Horario!.Contains("21")))
                Assert.DoesNotContain(dias, x => x.UsuarioId == f.UsuarioId && x.Data == d.AddDays(1) && x.Horario!.StartsWith("8h"));
        }
        Assert.Equal(pessoas == 3, r.Avisos.Any(a => a.StartsWith("Domingo")));
        // cada uma: 2 folgas por semana cheia
        for (var w = new DateTime(2027, 2, 7); w.AddDays(6) <= fim; w = w.AddDays(7))
            foreach (var id in ids) Assert.Equal(5, dias.Count(x => x.UsuarioId == id && x.Data >= w && x.Data < w.AddDays(7)));
    }

    /// <summary>Rio Claro: uma pessoa por domingo, continuando o rodízio de janeiro/2027.</summary>
    [Fact]
    public async Task Rio_Claro_tem_uma_pessoa_por_domingo_em_rodizio()
    {
        var empresa = Guid.NewGuid(); var loja = GeradorEscalaService.LojaRioClaro;
        await using var db = new SistemaDbContext(new DbContextOptionsBuilder<SistemaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var ids = new List<Guid>();
        foreach (var nome in new[] { "Deyvid", "Laisla", "Vanessa" })
        {
            var u = Usuario.CriarColaborador(empresa, nome);
            u.ConcederAcesso($"{nome}@teste.com", "x", "Atendente"); u.DefinirUnidade(loja);
            db.Usuarios.Add(u); ids.Add(u.Id);
        }
        var (d, l, v) = (ids[0], ids[1], ids[2]);
        foreach (var (dom, quem) in new[] { (new DateTime(2027, 1, 17), l), (new DateTime(2027, 1, 24), v), (new DateTime(2027, 1, 31), d) })
            foreach (var id in ids)
                db.EscalasDia.Add(EscalaDia.Criar(empresa, loja, id, dom, id == quem ? "Trabalho" : "Folga", id == quem ? "8h–14h" : null, null));
        await db.SaveChangesAsync();

        var ini = new DateTime(2027, 2, 1); var fim = new DateTime(2027, 3, 31);
        var r = await new GeradorEscalaService(db).GerarAsync(empresa, loja, ini, fim);

        var dias = await db.EscalasDia.Where(e => e.Tipo == "Trabalho" && e.Data >= ini).ToListAsync();
        var domingos = dias.Where(x => x.Data.DayOfWeek == DayOfWeek.Sunday).OrderBy(x => x.Data).Select(x => (x.Data, x.UsuarioId)).ToList();
        var esperado = Enumerable.Range(0, 8).Select(i => (new DateTime(2027, 2, 7).AddDays(7 * i), new[] { l, v, d }[i % 3])).ToList();
        Assert.Equal(esperado, domingos);
        Assert.DoesNotContain(r.Avisos, a => a.StartsWith("Domingo"));
        for (var dia = ini; dia <= fim; dia = dia.AddDays(1))
            if (dia.DayOfWeek != DayOfWeek.Sunday) Assert.True(dias.Count(x => x.Data == dia) >= 2, $"{dia:dd/MM}");
        for (var w = new DateTime(2027, 2, 7); w.AddDays(6) <= fim; w = w.AddDays(7))
            foreach (var id in ids) Assert.Equal(5, dias.Count(x => x.UsuarioId == id && x.Data >= w && x.Data < w.AddDays(7)));
        foreach (var f in dias.Where(x => x.Horario!.Contains("21")))
            Assert.DoesNotContain(dias, x => x.UsuarioId == f.UsuarioId && x.Data == f.Data.AddDays(1) && x.Horario!.StartsWith("8h"));
    }
}
