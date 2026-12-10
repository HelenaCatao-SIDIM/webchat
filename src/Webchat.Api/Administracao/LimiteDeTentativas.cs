using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Webchat.Configuracao;

namespace Webchat.Administracao;

/// <summary>
/// Tentativas erradas de login por e-mail, em memória (10 em 3 minutos, o mesmo número do login do SINC). Por e-mail e
/// não por IP: atrás do nginx todos chegam do mesmo endereço. Entrar certo zera a conta.
/// </summary>
public sealed class LimiteDeTentativas(IOptions<AdministracaoOptions> opcoes, TimeProvider relogio)
{
    private readonly ConcurrentDictionary<string, Queue<DateTimeOffset>> _falhas = new(StringComparer.Ordinal);

    /// <summary>Se ainda pode tentar: menos falhas recentes que o limite.</summary>
    public bool Permitir(string email)
    {
        if (!_falhas.TryGetValue(email, out var fila)) return true;
        lock (fila)
        {
            Limpar(fila);
            return fila.Count < opcoes.Value.TentativasDeLogin;
        }
    }

    public void RegistrarFalha(string email)
    {
        if (_falhas.Count > 10_000) EsquecerAsAntigas();
        var fila = _falhas.GetOrAdd(email, _ => new Queue<DateTimeOffset>());
        lock (fila)
        {
            Limpar(fila);
            fila.Enqueue(relogio.GetUtcNow());
        }
    }

    public void Zerar(string email) => _falhas.TryRemove(email, out _);

    /// <summary>
    /// Para a memória não crescer sem fim: esquece só os e-mails sem falha recente. Nunca apaga tudo, senão quem tenta
    /// senhas de um e-mail zeraria a conta dele errando com milhares de outros.
    /// </summary>
    private void EsquecerAsAntigas()
    {
        foreach (var (email, fila) in _falhas)
        {
            bool vazia;
            lock (fila)
            {
                Limpar(fila);
                vazia = fila.Count == 0;
            }
            if (vazia) _falhas.TryRemove(new KeyValuePair<string, Queue<DateTimeOffset>>(email, fila));
        }
    }

    private void Limpar(Queue<DateTimeOffset> fila)
    {
        var limite = relogio.GetUtcNow() - TimeSpan.FromMinutes(opcoes.Value.MinutosDeTentativas);
        while (fila.Count > 0 && fila.Peek() <= limite) fila.Dequeue();
    }
}
