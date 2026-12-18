using MediatR;
using Sistema.Domain.Auth;
using Sistema.Domain.Cadastros.Interfaces;
using Sistema.Domain.Shared.Interfaces;

namespace Sistema.Application.Auth.Commands;

/// <summary>Troca a senha inicial (CPF) pela senha escolhida pela própria pessoa e devolve um token normal.</summary>
public record TrocarSenhaInicialCommand(Guid UsuarioId, string NovaSenha) : IRequest<LoginResult>;

public class TrocarSenhaInicialHandler(IUsuarioRepository repo, IJwtTokenService jwt, IUnitOfWork uow)
    : IRequestHandler<TrocarSenhaInicialCommand, LoginResult>
{
    public async Task<LoginResult> Handle(TrocarSenhaInicialCommand cmd, CancellationToken ct)
    {
        var u = await repo.ObterPorIdAsync(cmd.UsuarioId, ct);
        if (u is null || !u.Ativo || string.IsNullOrEmpty(u.SenhaHash))
            throw new InvalidOperationException("Acesso não encontrado.");
        // Só vale enquanto a senha atual ainda é a inicial; um token antigo não troca a senha de novo.
        if (u.SenhaPadrao() is not { } padrao || !BCrypt.Net.BCrypt.Verify(padrao, u.SenhaHash))
            throw new InvalidOperationException("A senha já foi trocada. Saia e entre com a senha nova.");
        if (u.ErroNovaSenha(cmd.NovaSenha) is { } erro) throw new InvalidOperationException(erro);

        u.AlterarSenha(BCrypt.Net.BCrypt.HashPassword(cmd.NovaSenha));
        repo.Atualizar(u);
        await uow.SalvarAsync(ct);
        return new LoginResult(jwt.GerarToken(u), u.Nome, u.Perfil ?? "", jwt.Expiracao, u.EmpresaId, u.Id, u.LocalEstoqueId);
    }
}
