using Microsoft.Extensions.Options;
using Webchat.Administracao;
using Webchat.Configuracao;

namespace Webchat.Tests;

/// <summary>O limite de tentativas de login (RN-AD-01), sem banco: só a conta em memória.</summary>
public class LimiteDeTentativasTests
{
    private sealed class Relogio : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private static (LimiteDeTentativas Limite, Relogio Relogio) Novo()
    {
        var relogio = new Relogio();
        var opcoes = Options.Create(new AdministracaoOptions { TentativasDeLogin = 3, MinutosDeTentativas = 3 });
        return (new LimiteDeTentativas(opcoes, relogio), relogio);
    }

    [Fact]
    public void Falhas_com_milhares_de_outros_emails_nao_zeram_a_conta_de_um_email()
    {
        var (limite, _) = Novo();
        for (var i = 0; i < 3; i++) limite.RegistrarFalha("alvo@example.com");
        Assert.False(limite.Permitir("alvo@example.com"));

        for (var i = 0; i < 10_050; i++) limite.RegistrarFalha($"outro{i}@example.com");

        Assert.False(limite.Permitir("alvo@example.com"));
    }

    [Fact]
    public void A_conta_vence_depois_da_janela_e_entrar_certo_zera()
    {
        var (limite, relogio) = Novo();
        for (var i = 0; i < 3; i++) limite.RegistrarFalha("pessoa@example.com");
        Assert.False(limite.Permitir("pessoa@example.com"));

        relogio.Agora = relogio.Agora.AddMinutes(3).AddSeconds(1);
        Assert.True(limite.Permitir("pessoa@example.com"));

        for (var i = 0; i < 2; i++) limite.RegistrarFalha("pessoa@example.com");
        limite.Zerar("pessoa@example.com");
        limite.RegistrarFalha("pessoa@example.com");
        limite.RegistrarFalha("pessoa@example.com");
        Assert.True(limite.Permitir("pessoa@example.com"));
    }
}
