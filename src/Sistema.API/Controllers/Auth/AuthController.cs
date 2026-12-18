using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sistema.Application.Auth.Commands;

namespace Sistema.API.Controllers.Auth;

[ApiController]
[Route("api/auth")]
public class AuthController(IMediator mediator) : ControllerBase
{
    /// <summary>Autentica o usuário e retorna um token JWT.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginCommand cmd, CancellationToken ct)
    {
        try
        {
            var resultado = await mediator.Send(cmd, ct);
            return Ok(resultado);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { mensagem = ex.Message });
        }
    }

    public record TrocarSenhaReq(string NovaSenha);

    /// <summary>Primeiro acesso: troca a senha inicial (CPF) pela senha da própria pessoa.</summary>
    [HttpPost("trocar-senha-inicial")]
    [Authorize]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> TrocarSenhaInicial([FromBody] TrocarSenhaReq req, CancellationToken ct)
    {
        var sub = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(sub, out var id)) return Unauthorized();
        try { return Ok(await mediator.Send(new TrocarSenhaInicialCommand(id, req.NovaSenha), ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { mensagem = ex.Message }); }
    }

    /// <summary>Cria um novo usuário (apenas Administrador).</summary>
    [HttpPost("usuarios")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> CriarUsuario([FromBody] CriarUsuarioCommand cmd, CancellationToken ct)
    {
        var id = await mediator.Send(cmd, ct);
        return Ok(new { id });
    }
}
