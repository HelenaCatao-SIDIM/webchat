# Changelog / Release Notes

O que mudou em cada versão do webchat, para quem usa, para o suporte e para a gestão. Só entra o que foi entregue.

## Formato

```
## Webchat X.Y.Z — dd/mm/aaaa

NOVO
- <o que passou a existir, para quem usa>. (RN-XX-00, ADR-000)

ALTERADO
- <o que mudou de comportamento>. (RN-XX-00)

CORRIGIDO
- <o que estava errado e foi corrigido>.

REMOVIDO
- <o que deixou de existir>.
```

## Não lançado

A documentação do produto foi criada em 09/12/2026 (Especificação v1.0, ADR-001 a ADR-010).

NOVO
- Serviço do webchat (M1), ainda só em desenvolvimento, com uma IA simulada: a janela do Sidinho abre com a saudação, a pessoa pergunta, vê "digitando…" e, depois de 20 segundos, "Ainda estou verificando…"; a resposta chega mesmo que a janela seja fechada no meio da espera. (RN-CV-02 a RN-CV-05, ADR-006)
- "Isso ajudou?" com Sim e Não em cada resposta do Sidinho com texto da IA, uma vez por resposta. (RN-CV-07)
- Quando a IA marca "precisa de pessoa", a janela mostra a orientação da IA e o texto que manda procurar o atendimento no balão do canto da tela; a conversa fica marcada. (RN-CV-08, RN-IA-05)
- IA fora do ar, lenta demais ou com resposta inválida: a janela mostra a falha com "Tentar de novo". (RN-CV-09, RN-IA-04)
- Limites de tamanho da mensagem e de perguntas por hora, "Nova conversa" e encerramento por inatividade. (RN-CV-10, RN-CV-11)
- Chave geral, passe do chat conferido pelo webchat e sistema sem IA recusado: a janela mostra o texto de indisponível. (RN-BO-02, RN-IA-01, ADR-004)
- Conversas, mensagens e eventos gravados no banco do webchat; eventos só recebem inclusões; nada do texto das conversas vai para o log. (ADR-009)
- Página de teste que faz o papel do ERP com o `sinc.js`, só em desenvolvimento.

ALTERADO
- Especificação v1.1: esclarecimentos de RN-CV-02, RN-CV-08 a RN-CV-11 e RN-IA-02 encontrados na construção do M1, sem mudar o que foi decidido.
