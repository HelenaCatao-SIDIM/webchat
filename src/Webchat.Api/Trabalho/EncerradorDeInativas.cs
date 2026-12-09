using Microsoft.Extensions.Options;
using Webchat.Configuracao;
using Webchat.Conversas;

namespace Webchat.Trabalho;

/// <summary>RN-CV-11: encerra de tempos em tempos as conversas paradas além do limite de inatividade.</summary>
public sealed class EncerradorDeInativas(
    IServiceScopeFactory escopos,
    IOptions<TrabalhoOptions> trabalho,
    TimeProvider relogio,
    ILogger<EncerradorDeInativas> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        if (!trabalho.Value.Ativo) return;

        var intervalo = TimeSpan.FromMinutes(Math.Max(1, trabalho.Value.MinutosEntreVarredurasDeInativas));
        try
        {
            while (!parar.IsCancellationRequested)
            {
                try
                {
                    await using var escopo = escopos.CreateAsyncScope();
                    var servico = escopo.ServiceProvider.GetRequiredService<ServicoDeConversas>();
                    var encerradas = await servico.EncerrarInativasAsync(null, parar);
                    if (encerradas > 0) log.LogInformation("{Quantidade} conversas encerradas por inatividade.", encerradas);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Falha ao encerrar as conversas inativas.");
                }

                await Task.Delay(intervalo, relogio, parar);
            }
        }
        catch (OperationCanceledException) when (parar.IsCancellationRequested)
        {
        }
    }
}
