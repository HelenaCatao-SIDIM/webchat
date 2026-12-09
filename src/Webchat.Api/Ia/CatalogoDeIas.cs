using Microsoft.Extensions.Options;
using Webchat.Configuracao;

namespace Webchat.Ia;

/// <summary>Seção <c>Ias</c>: uma IA por código de sistema (RN-IA-01).</summary>
public sealed class IasOptions : Dictionary<string, IaOptions>
{
    public const string Secao = "Ias";

    public IasOptions() : base(StringComparer.OrdinalIgnoreCase) { }
}

/// <summary>Cria o cliente de uma IA configurada. No M1 só a simulada; o cliente HTTP do contrato chega no M2.</summary>
public interface IFabricaDeClientesDeIa
{
    IClienteDeIa Criar(string sistema, IaOptions ia);
}

public sealed class FabricaDeClientesDeIa(TimeProvider relogio) : IFabricaDeClientesDeIa
{
    public IClienteDeIa Criar(string sistema, IaOptions ia) =>
        ia.Simulada
            ? new IaSimulada(TimeSpan.FromMilliseconds(Math.Max(0, ia.AtrasoSimuladoMs)), relogio)
            : throw new InvalidOperationException($"IA de verdade ainda não suportada: {sistema}.");
}

/// <summary>Diz se o sistema tem IA e entrega o cliente dela (RN-IA-01).</summary>
public sealed class CatalogoDeIas(IOptionsMonitor<IasOptions> ias, IFabricaDeClientesDeIa fabrica)
{
    public bool TemIa(string sistema) => Configuracao(sistema) is not null;

    public IaOptions? Configuracao(string sistema) =>
        ias.CurrentValue.TryGetValue(sistema, out var ia) && ia.Simulada ? ia : null;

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
