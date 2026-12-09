using System.Threading.Channels;

namespace Webchat.Trabalho;

/// <summary>Acorda o trabalhador quando chega pergunta, para não esperar a próxima volta.</summary>
public sealed class SinalDePerguntas
{
    private readonly Channel<bool> _canal = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Avisar() => _canal.Writer.TryWrite(true);

    /// <summary>Espera um aviso ou o tempo passar, o que vier primeiro.</summary>
    public async Task EsperarAsync(TimeSpan ate, CancellationToken ct)
    {
        using var tempo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        tempo.CancelAfter(ate);
        try
        {
            await _canal.Reader.ReadAsync(tempo.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
        }
    }
}
