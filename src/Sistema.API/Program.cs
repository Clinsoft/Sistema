using Hangfire;
using Sistema.API.Extensions;
using Sistema.API.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Marca da instância (white-label). Bind por cima dos padrões (= EcoGranel), então chaves
// ausentes na config mantêm o comportamento atual. Uma instância nova (ex.: Natural Sistemas)
// define a seção "Branding" no appsettings/variáveis de ambiente.
var branding = new Sistema.Infrastructure.Branding.BrandingOptions();
builder.Configuration.GetSection(Sistema.Infrastructure.Branding.BrandingOptions.Section).Bind(branding);
Sistema.Infrastructure.Branding.BrandingRuntime.Atual = branding;
builder.Services.AddSingleton(branding);

builder.Services.AddMemoryCache();
builder.Services.AddControllers(o =>
{
    o.Filters.Add<Sistema.API.Auth.IsolamentoEmpresaFilter>();
    o.Filters.Add<Sistema.API.Auth.AssinaturaGateFilter>();   // gate por plano/status (SaaS)
});

// Rate limiting (anti força-bruta) por IP do cliente (X-Forwarded-For atrás do nginx).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Atrás do nginx o IP real vem em X-Real-IP (o nginx não envia X-Forwarded-For aqui).
    static string Ip(HttpContext c)
    {
        var real = c.Request.Headers["X-Real-IP"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(real)) return real.Trim();
        var fwd = c.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(fwd)) return fwd.Split(',')[0].Trim();
        return c.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
    }
    options.AddPolicy("login", c => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        Ip(c), _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        { Window = TimeSpan.FromMinutes(1), PermitLimit = 15, QueueLimit = 0 }));
    options.AddPolicy("reset", c => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        Ip(c), _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        { Window = TimeSpan.FromMinutes(15), PermitLimit = 5, QueueLimit = 0 }));
});

// Auditoria: usuário atual (via HttpContext) para o log de auditoria
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<Sistema.Domain.Shared.Interfaces.ICurrentUser, Sistema.API.Auth.CurrentUser>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = $"{branding.Nome} API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new()
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header
    });
    c.AddSecurityRequirement(new()
    {
        {
            new() { Reference = new() { Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme, Id = "Bearer" } },
            []
        }
    });
});

builder.Services.AddAuthentication(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        var key = System.Text.Encoding.UTF8.GetBytes(
            builder.Configuration["Jwt:Secret"] ?? throw new InvalidOperationException("Jwt:Secret não configurado."));
        opt.TokenValidationParameters = new()
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(key),
            ValidateIssuer = false,
            ValidateAudience = false,
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Atrás do nginx: usa o IP real do cliente (X-Forwarded-For) — vale como prova nos aceites (escala, contrato).
app.UseForwardedHeaders(new Microsoft.AspNetCore.Builder.ForwardedHeadersOptions
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                     | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
});   // por padrão só confia em proxy local (127.0.0.1), que é o nginx
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseHttpsRedirection();

// Comprovantes de pagamento são dados sensíveis: bloqueia o acesso direto por URL
// pública (wwwroot/uploads/comprovantes). Só via endpoint autenticado
// /api/contas-pagar/comprovante-arquivo. Os demais uploads (fotos etc.) seguem públicos.
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/uploads/comprovantes"))
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});

app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Primeiro acesso: quem ainda usa a senha inicial (CPF) só consegue trocar a senha.
app.Use(async (context, next) =>
{
    if (context.User.HasClaim("trocarSenha", "1")
        && !context.Request.Path.StartsWithSegments("/api/auth"))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new { mensagem = "Crie sua senha para continuar." });
        return;
    }
    await next();
});

// Blindagem do perfil "Contador": acesso total só às áreas fiscal/contábil;
// leitura (GET) no restante; escrita e módulos sensíveis (folha, financeiro,
// vendas, usuários) bloqueados. Reforça as travas de tela/rota do frontend.
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;
    if (context.User.Identity?.IsAuthenticated == true
        && context.User.IsInRole("Contador")
        && path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
    {
        static bool Comeca(string p, string prefixo) => p.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase);

        // Área do contador (acesso total) e autenticação (sempre liberada).
        var areaContador = Comeca(path, "/api/contabilidade") || Comeca(path, "/api/auth");

        var metodo = context.Request.Method;
        var escrita = HttpMethods.IsPost(metodo) || HttpMethods.IsPut(metodo)
                   || HttpMethods.IsPatch(metodo) || HttpMethods.IsDelete(metodo);

        // Módulos sensíveis: bloqueados até para leitura.
        string[] sensiveis =
        [
            "/api/usuarios", "/api/folha", "/api/das", "/api/despesas-fixas",
            "/api/financeiro", "/api/contas-pagar", "/api/contas-receber", "/api/crediario",
            "/api/relatorios", "/api/vendas", "/api/caixa", "/api/sessoes",
            "/api/marketing", "/api/whatsapp", "/api/fiscal"
        ];
        var sensivel = sensiveis.Any(s => Comeca(path, s));

        if (!areaContador && (sensivel || escrita))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { mensagem = "Acesso restrito para o perfil Contador." });
            return;
        }
    }
    await next();
});

app.UseHangfireDashboard("/jobs", new DashboardOptions
{
    Authorization = new[] { new Sistema.API.Auth.HangfireLocalDashboardFilter() }
});

// Registrar jobs recorrentes — TODOS no fuso de Brasília (o Hangfire usa UTC por padrão,
// o que rodava 3h adiantado; na taxa isso ainda processava um dia a menos).
var tzBrasil = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
var optsBR = new RecurringJobOptions { TimeZone = tzBrasil };

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.GerarEscalaJob>(
    "escala-gerar-bimestral",
    job => job.ExecutarAsync(),
    "0 6 10 * *", optsBR);   // dia 10, 06:00 BRT (o job só age nos meses ímpares)

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Equipe.DesligamentoJob>(
    "desligamento-aplicar",
    job => job.ExecutarAsync(),
    "10 0 * * *", optsBR);   // 00:10 BRT — fim do aviso trabalhado: tira o acesso e a escala

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.AtestadoPrazoJob>(
    "atestado-prazo",
    job => job.ExecutarAsync(),
    "5 * * * *", optsBR);   // de hora em hora — atestado sem anexo após 48h vira falta

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.AdmissaoPrazoJob>(
    "admissao-prazo",
    job => job.ExecutarAsync(),
    "30 3 * * *", optsBR);   // 03:30 BRT — cancela processo vencido esperando a candidata

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.EstoqueAlertaJob>(
    "estoque-alerta-minimo",
    job => job.ExecutarAsync(),
    "0 8 * * *", optsBR);   // 08:00 BRT

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.CrediarioLembreteJob>(
    "crediario-lembrete-parcelas",
    job => job.ExecutarAsync(),
    "0 9 * * *", optsBR);   // 09:00 BRT

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.FinanceiroAlertaJob>(
    "financeiro-alerta-vencimentos",
    job => job.ExecutarAsync(),
    "0 8 * * *", optsBR);   // 08:00 BRT

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.RecebivelCartaoBaixaJob>(
    "recebivel-cartao-baixa-automatica",
    job => job.ExecutarAsync(),
    "0 7 * * *", optsBR);   // 07:00 BRT — marca Recebido quando o crédito cai (D+prazo)
// Roda uma vez ao subir para regularizar os recebíveis já vencidos.
BackgroundJob.Enqueue<Sistema.Infrastructure.Jobs.RecebivelCartaoBaixaJob>(
    job => job.ExecutarAsync());

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.TaxaCartaoDespesaJob>(
    "taxa-cartao-despesa-variavel",
    job => job.ExecutarAsync(),
    "30 0 * * *", optsBR);  // 00:30 BRT — lança a taxa do DIA ANTERIOR (já fechado)
// Roda uma vez ao subir para gerar as despesas dos dias já fechados (não o dia corrente).
BackgroundJob.Enqueue<Sistema.Infrastructure.Jobs.TaxaCartaoDespesaJob>(
    job => job.ExecutarAsync());

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.BackupJob>(
    "backup-banco-dados",
    job => job.ExecutarAsync(),
    "0 2 * * *", optsBR);   // 02:00 BRT

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.ValidadeJob>(
    "validade-monitoramento",
    job => job.ExecutarAsync(),
    "0 8 * * *", optsBR);   // 08:00 BRT — verifica vencimentos e gera promoções

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.PreencherImagensProdutoJob>(
    "produto-imagens-diaria",
    job => job.ExecutarAsync(),
    "0 3 * * *", optsBR);   // 03:00 BRT — até 20 fotos/dia (limite grátis do Cosmos)

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.CategoriaProdutoJob>(
    "produto-categoria-diaria",
    job => job.ExecutarAsync(),
    "0 4 * * *", optsBR);   // 04:00 BRT — categoriza local (regra+marca, grátis) + até 20/dia via Cosmos p/ o resto e CEST
// Roda uma vez ao subir para começar já o preenchimento do dia.
BackgroundJob.Enqueue<Sistema.Infrastructure.Jobs.PreencherImagensProdutoJob>(
    job => job.ExecutarAsync());

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.WhatsAppDisparoJob>(
    "whatsapp-disparos-automaticos",
    job => job.ExecutarAsync(),
    "0 8 * * *", optsBR);   // 08:00 BRT — aniversariantes, promoções, novidades

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.ResumoDiarioJob>(
    "whatsapp-resumo-diario-gestor",
    job => job.ExecutarAsync(),
    "15 21 * * *", optsBR);  // 21:15 BRT — resumo do dia (vendas por loja) p/ acompanhar o fechamento

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.LimparVendasAbertasJob>(
    "limpar-vendas-abertas",
    job => job.ExecutarAsync(),
    "0 * * * *", optsBR);   // de hora em hora — descarta vendas em aberto há +6h

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.AssinaturaStatusJob>(
    "assinaturas-bloqueio",
    job => job.ExecutarAsync(),
    "10 */6 * * *", optsBR);   // a cada 6h — bloqueia trial expirado / inadimplência (SaaS)

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.AssinaturaLembreteJob>(
    "assinaturas-lembretes",
    job => job.ExecutarAsync(),
    "0 12 * * *", optsBR);   // 12h — régua de lembretes de vencimento (trial/assinatura)

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.RetransmitirNotasPendentesJob>(
    "nfce-retransmitir-pendentes",
    job => job.ExecutarAsync(),
    "*/30 * * * *", optsBR); // a cada 30 min — reenfileira NFC-e presas em 'Transmitindo' (SEFAZ fora)

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.FolhaPagamentoJob>(
    "folha-previsao-mensal",
    job => job.ExecutarAsync(),
    "0 6 1 * *", optsBR);   // 06:00 BRT do dia 1º — previsão de salários + FGTS/INSS da folha

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.ExpurgoDadosSensiveisJob>(
    "lgpd-expurgo-fotos-aceite",
    job => job.ExecutarAsync(),
    "0 4 * * *", optsBR);   // 04:00 BRT — apaga foto de rosto de aceites após a retenção (LGPD)

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.ArquivarDemonstrativosJob>(
    "premiacao-arquivar-demonstrativos",
    job => job.ExecutarAsync(),
    "0 5 2 * *", optsBR);   // 05:00 BRT do dia 2 — arquiva o demonstrativo do mês anterior por colaborador

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.DespesasFixasJob>(
    "despesas-fixas-mensais",
    job => job.ExecutarAsync(),
    "10 6 1 * *", optsBR);  // 06:10 BRT do dia 1º — mensalidades fixas (contador, aluguel, etc.)

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.WhatsAppSlaJob>(
    "whatsapp-sla-6h",
    job => job.ExecutarAsync(),
    "15 * * * *", optsBR);  // toda hora (min 15) — penaliza conversas sem resposta em 6h úteis

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.FechamentoCaixaJob>(
    "caixa-fechamento-automatico",
    job => job.ExecutarAsync(),
    "0 3 * * *", optsBR);   // 03:00 BRT — fecha caixas deixados abertos de dias anteriores

RecurringJob.AddOrUpdate<Sistema.Infrastructure.Jobs.CobrancaOnlineJob>(
    "cobranca-online-confirmar",
    job => job.ExecutarAsync(),
    "* * * * *", optsBR);   // a cada minuto — confirma Pix/link pagos mesmo com o PDV fechado

app.MapControllers();

app.Run();
