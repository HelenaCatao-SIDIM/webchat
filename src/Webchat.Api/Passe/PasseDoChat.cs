using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Webchat.Configuracao;
using Webchat.Conversas;
using Webchat.Dominio;
using Webchat.Ia;

namespace Webchat.Passe;

/// <summary>Conferência do passe do chat (ADR-004).</summary>
public static class PasseDoChat
{
    public const string Esquema = "PasseDoChat";
    public const string ClaimSistema = "sistema";
    public const string ClaimTenant = "tenant_id";
    public const string ClaimPessoa = "external_user_id";

    /// <summary>Segredo de appsettings.Development.json. Fora do desenvolvimento o serviço não sobe com ele.</summary>
    public const string SegredoDeDesenvolvimento = "segredo-de-desenvolvimento-do-passe-do-chat-nunca-usar-em-producao";

    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(10);

    public static IServiceCollection AddPasseDoChat(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddOptions<PasseOptions>().Bind(configuracao.GetSection(PasseOptions.Secao)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<PasseOptions>, ValidacaoDoPasse>();

        services.AddAuthentication(Esquema).AddJwtBearer(Esquema);

        // Configurado na hora de usar, para que os testes possam trocar o segredo.
        services.AddOptions<JwtBearerOptions>(Esquema).Configure<IOptions<PasseOptions>>((jwt, passe) =>
        {
            jwt.MapInboundClaims = false;
            jwt.RequireHttpsMetadata = false;
            jwt.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = passe.Value.Emissor,
                ValidAudience = passe.Value.Publico,
                IssuerSigningKey = Chave(passe.Value.Segredo),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                RequireExpirationTime = true,
                RequireSignedTokens = true,
                ClockSkew = TimeSpan.FromSeconds(30),
            };
            jwt.Events = new JwtBearerEvents
            {
                OnChallenge = async contexto =>
                {
                    contexto.HandleResponse();
                    contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    var servicos = contexto.HttpContext.RequestServices;
                    var texto = servicos.GetRequiredService<IOptionsSnapshot<ChatOptions>>().Value.Textos.FalhaDeIdentificacao;
                    await servicos.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
                    {
                        HttpContext = contexto.HttpContext,
                        ProblemDetails = ErroDoChat.Problema(StatusCodes.Status401Unauthorized, "passe_invalido", texto),
                    });
                },
            };
        });

        services.AddAuthorization();
        return services;
    }

    public static SymmetricSecurityKey Chave(string segredo) => new(Encoding.UTF8.GetBytes(segredo));

    /// <summary>
    /// Exige o passe e confere a chave geral (RN-BO-02) e se o sistema tem IA (RN-IA-01).
    /// A pessoa fica disponível para a rota por <see cref="PessoaDoPasse(HttpContext)"/>.
    /// </summary>
    public static RouteGroupBuilder ExigirPasse(this RouteGroupBuilder grupo)
    {
        grupo.RequireAuthorization(politica => politica
            .AddAuthenticationSchemes(Esquema)
            .RequireAuthenticatedUser());

        grupo.AddEndpointFilter(async (contexto, proximo) =>
        {
            var http = contexto.HttpContext;
            var chat = http.RequestServices.GetRequiredService<IOptionsSnapshot<ChatOptions>>().Value;
            var ias = http.RequestServices.GetRequiredService<CatalogoDeIas>();
            var usuario = http.User;

            // Passe bem assinado mas sem sistema, cliente ou pessoa também é passe inválido (401, não 403).
            var pessoa = new Pessoa(
                (usuario.FindFirst(ClaimSistema)?.Value ?? "").Trim().ToLowerInvariant(),
                (usuario.FindFirst(ClaimTenant)?.Value ?? "").Trim(),
                (usuario.FindFirst(ClaimPessoa)?.Value ?? "").Trim());

            if (pessoa.Sistema.Length == 0 || pessoa.TenantId.Length == 0 || pessoa.ExternalUserId.Length == 0
                || pessoa.Sistema.Length > 50 || pessoa.TenantId.Length > 100 || pessoa.ExternalUserId.Length > 100)
            {
                return ErroDoChat.Resultado(StatusCodes.Status401Unauthorized, "passe_invalido", chat.Textos.FalhaDeIdentificacao);
            }

            if (!chat.Ativo || !ias.TemIa(pessoa.Sistema))
                return ErroDoChat.Resultado(StatusCodes.Status503ServiceUnavailable, "indisponivel", chat.Textos.Indisponivel);

            http.Items[typeof(Pessoa)] = pessoa;
            try
            {
                return await proximo(contexto);
            }
            catch (ErroDoChat erro)
            {
                return erro.ComoResultado();
            }
        });

        return grupo;
    }

    public static Pessoa PessoaDoPasse(this HttpContext http) =>
        http.Items[typeof(Pessoa)] as Pessoa
        ?? throw new InvalidOperationException("Rota sem ExigirPasse.");
}

/// <summary>O serviço não sobe com segredo curto nem, fora do desenvolvimento, com o segredo de desenvolvimento.</summary>
internal sealed class ValidacaoDoPasse(IHostEnvironment ambiente) : IValidateOptions<PasseOptions>
{
    public ValidateOptionsResult Validate(string? nome, PasseOptions opcoes)
    {
        if (Encoding.UTF8.GetByteCount(opcoes.Segredo) < 32)
            return ValidateOptionsResult.Fail("Passe:Segredo precisa de pelo menos 32 bytes. Configure pela variável de ambiente Passe__Segredo.");
        if (!ambiente.IsDevelopment() && opcoes.Segredo == PasseDoChat.SegredoDeDesenvolvimento)
            return ValidateOptionsResult.Fail("Passe:Segredo está com o segredo de desenvolvimento fora do desenvolvimento.");
        if (string.IsNullOrWhiteSpace(opcoes.Emissor) || string.IsNullOrWhiteSpace(opcoes.Publico))
            return ValidateOptionsResult.Fail("Passe:Emissor e Passe:Publico são obrigatórios.");
        return ValidateOptionsResult.Success;
    }
}

/// <summary>Emite passes como o SINC emite. Só para a página de teste e os testes.</summary>
public sealed class GeradorDePasse(IOptions<PasseOptions> opcoes, TimeProvider relogio)
{
    public string Gerar(string sistema, string tenantId, string externalUserId, TimeSpan? validade = null, string? segredo = null)
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        var vale = validade ?? PasseDoChat.Validade;
        var descricao = new SecurityTokenDescriptor
        {
            Issuer = opcoes.Value.Emissor,
            Audience = opcoes.Value.Publico,
            IssuedAt = vale > TimeSpan.Zero ? agora : agora + vale - TimeSpan.FromMinutes(1),
            NotBefore = vale > TimeSpan.Zero ? agora : agora + vale - TimeSpan.FromMinutes(1),
            Expires = agora + vale,
            Claims = new Dictionary<string, object>
            {
                [PasseDoChat.ClaimSistema] = sistema,
                [PasseDoChat.ClaimTenant] = tenantId,
                [PasseDoChat.ClaimPessoa] = externalUserId,
            },
            SigningCredentials = new SigningCredentials(
                PasseDoChat.Chave(segredo ?? opcoes.Value.Segredo), SecurityAlgorithms.HmacSha256),
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descricao);
    }
}
