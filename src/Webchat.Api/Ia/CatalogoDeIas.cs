using Microsoft.Extensions.Options;
using Webchat.Configuracao;

namespace Webchat.Ia;

/// <summary>Seção <c>Ias</c>: uma IA por código de sistema (RN-IA-01).</summary>
public sealed class IasOptions : Dictionary<string, IaOptions>
{
    public const string Secao = "Ias";

    public IasOptions() : base(StringComparer.OrdinalIgnoreCase) { }
}

/// <summary>Cria o cliente de uma IA configurada: a simulada ou a de verdade, por HTTP (ADR-007).</summary>
public interface IFabricaDeClientesDeIa
{
    IClienteDeIa Criar(string sistema, IaOptions ia);
}

public sealed class FabricaDeClientesDeIa(TimeProvider relogio, IHttpClientFactory http) : IFabricaDeClientesDeIa
{
    public IClienteDeIa Criar(string sistema, IaOptions ia)
    {
        if (ia.Simulada) return new IaSimulada(TimeSpan.FromMilliseconds(Math.Max(0, ia.AtrasoSimuladoMs)), relogio);
        if (!ia.TemEndereco(out var endereco) || string.IsNullOrWhiteSpace(ia.Credencial))
            throw new InvalidOperationException($"IA sem endereço ou credencial: {sistema}.");
        return new ClienteHttpDeIa(http.CreateClient(ClienteHttpDeIa.NomeDoCliente), endereco, ia.Credencial);
    }
}

/// <summary>Diz se o sistema tem IA e entrega o cliente dela (RN-IA-01).</summary>
public sealed class CatalogoDeIas(IOptionsMonitor<IasOptions> ias, IFabricaDeClientesDeIa fabrica)
{
    public bool TemIa(string sistema) => Configuracao(sistema) is not null;

    /// <summary>A IA do sistema, se estiver completa: simulada, ou com endereço e credencial.</summary>
    public IaOptions? Configuracao(string sistema) =>
        ias.CurrentValue.TryGetValue(sistema, out var ia) && ia.Completa() ? ia : null;

    public IClienteDeIa Cliente(string sistema)
    {
        var ia = Configuracao(sistema) ?? throw new InvalidOperationException($"Sistema sem IA configurada: {sistema}.");
        return fabrica.Criar(sistema, ia);
    }

    public TimeSpan TempoLimite(string sistema) =>
        TimeSpan.FromSeconds(Math.Max(1, Configuracao(sistema)?.TempoLimiteSegundos ?? 200));

    public IEnumerable<(string Sistema, IaOptions Ia)> Todas() =>
        ias.CurrentValue.Select(par => (par.Key.ToLowerInvariant(), par.Value));
}

/// <summary>
/// Confere a seção <c>Ias</c> ao iniciar: IA de verdade com endereço válido e credencial; fora do desenvolvimento,
/// endereço <c>https</c> (ou na própria máquina) e credencial com 32 caracteres ou mais; IA simulada nunca em produção.
/// </summary>
public sealed class ValidacaoDasIas(IHostEnvironment ambiente) : IValidateOptions<IasOptions>
{
    public const int TamanhoMinimoDaCredencial = 32;

    public ValidateOptionsResult Validate(string? nome, IasOptions ias)
    {
        var erros = new List<string>();
        foreach (var (sistema, ia) in ias)
        {
            if (ia.TempoLimiteSegundos < 1) erros.Add($"Ias:{sistema}:TempoLimiteSegundos precisa ser positivo.");
            if (ia.Simulada)
            {
                if (ambiente.IsProduction()) erros.Add($"Ias:{sistema}: IA simulada não pode ser usada em produção.");
                continue;
            }

            if (!ia.TemEndereco(out var endereco))
                erros.Add($"Ias:{sistema}:Endereco precisa ser um endereço http ou https completo.");
            else if (!ambiente.IsDevelopment() && endereco.Scheme != Uri.UriSchemeHttps && !endereco.IsLoopback)
                erros.Add($"Ias:{sistema}:Endereco precisa ser https fora desta máquina.");

            if (string.IsNullOrWhiteSpace(ia.Credencial))
                erros.Add($"Ias:{sistema}:Credencial é obrigatória (variável de ambiente Ias__{sistema}__Credencial).");
            else if (!ambiente.IsDevelopment() && ia.Credencial.Trim().Length < TamanhoMinimoDaCredencial)
                erros.Add($"Ias:{sistema}:Credencial precisa ter {TamanhoMinimoDaCredencial} caracteres ou mais.");
        }

        return erros.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(erros);
    }
}
