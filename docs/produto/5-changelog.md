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
- O webchat chama a IA de verdade pelo servidor (M2): `POST` no endereço configurado, com a credencial do webchat, no contrato do ADR-007; o resultado inteiro (classificação, confiança, passos, evidências e métricas) fica guardado com a resposta. (RN-IA-02, RN-IA-03, ADR-007)
- Falhas da IA gravadas com o motivo: fora do ar, credencial recusada, erro, tempo limite ou resposta fora do contrato; a janela mostra a falha com "Tentar de novo". (RN-CV-09)
- Texto da IA que cita WhatsApp ou telefone não aparece na janela: vale só o encaminhamento do webchat. (RN-IA-05)
- SERPIA simulado para desenvolvimento (`tools/SerpiaSimulada`), no mesmo contrato e com a mesma credencial do SERPIA.
- As perguntas sobre o SERP são respondidas pelo SERPIA (M2), que só aceita chamadas com a credencial do webchat. (RN-IA-02, ADR-007)
- Quando o SERPIA encaminha (xingamento, irritação, dúvida repetida, pedido de atendente, andamento de demanda, assunto jurídico ou comercial, certificado, extrato bancário, medida de referência, nota aguardando, filtro inexistente ou resposta sem confirmação), a janela mostra a orientação, quando há, e o encaminhamento do webchat; o motivo fica guardado. Nenhum texto do SERPIA para o webchat cita WhatsApp ou telefone. (RN-CV-08, RN-IA-05, ADR-007)
- A tela e o erro da conversa vão ao SERPIA como contexto. (ADR-007)
- O encaminhamento tem um texto para cada motivo (pedido de atendente, xingamento, irritação, dúvida repetida, andamento de chamado, assunto jurídico ou comercial) e, depois de uma orientação do Sidinho, um complemento que não soa como se ele não tivesse ajudado. (RN-CV-08)
- No encaminhamento, a janela oferece um resumo da conversa (sistema, protocolo e as perguntas da pessoa) com "Enviar pelo WhatsApp", que abre o WhatsApp do suporte com o resumo escrito, e "Copiar resumo", para colar no balão de atendimento. Aparece uma vez por conversa, no último encaminhamento. O webchat não pede o telefone da pessoa. (RN-CV-08, ADR-011)
- Bolinha no SINC (M3), ainda só em desenvolvimento: para os clientes liberados no SINC Admin (por sistema e por cliente, com log de atividades), a bolinha do Sidinho aparece na tela do ERP acima do balão de atendimento e abre a janela do webchat no primeiro clique; o SINC entrega o passe do chat e um novo antes de o atual vencer; o X esconde até recarregar; com o webchat fora do ar, a janela mostra o texto de indisponível e o painel do SINC não muda. (RN-BO-01, RN-BO-03 a RN-BO-08, ADR-004, ADR-005)
- O SERPIA segue as diretrizes de comunicação do Sidinho e, no webchat, fala como o Sidinho: primeira pessoa, sem repreender, sem prometer o que não faz e sem dizer que o sistema não tem uma funcionalidade só porque não a encontrou. (RN-IA-06)
- Administração do webchat (M4), ainda só em desenvolvimento: a equipe da SIDIM entra com o e-mail e a senha do SINC. Só entra quem tem a permissão `webchat.conversas` ou o papel Administrador; usuário inativo não entra. Retirar a permissão, desativar o usuário ou trocar a senha no SINC encerra o acesso na próxima página. Depois de 10 tentativas erradas com o mesmo e-mail em 3 minutos, o login pede para esperar. (RN-AD-01, RN-AD-02, ADR-003)
- Lista das conversas, da mais recente para a mais antiga, com os nomes de sistema, cliente e pessoa da plataforma, filtros (período, sistema, cliente, origem, precisou de pessoa, avaliação "não ajudou") e os indicadores do período: conversas, abertas por erro, respostas que ajudaram, precisaram de pessoa, tempo médio de resposta e custo estimado da IA. Sem período escolhido, mostra os últimos 30 dias. (RN-AD-03, RN-AD-04, RN-AD-06)
- Busca pelo protocolo do resumo enviado ao suporte, como a pessoa digitar (`CH-000123`, `ch-123` ou `123`), que abre a conversa. (RN-AD-03, ADR-011)
- Detalhe da conversa, só leitura: as mensagens e, em cada resposta do Sidinho, o caminho da IA (classificação, confiança, motivo do encaminhamento, passos, evidências, tempo, tokens e custo) e a avaliação da pessoa; perguntas sem resposta com o motivo da falha. (RN-AD-05, RN-AD-07)
- A permissão `webchat.conversas` aparece no SINC Admin, em Papéis, no grupo "Webchat (Sidinho)": o webchat grava o próprio catálogo de permissões na plataforma ao subir. (RN-AD-02, ADR-003; no SINC, ADR-041)
- Implantação preparada (M6), ainda não feita no servidor:
  - o `bin/deploy` do webchat compila, confere a configuração e a plataforma, aplica as migrações e grava o catálogo antes de a publicação nova entrar no ar. Se algo faltar, ele diz o quê e o serviço continua com a versão anterior;
  - o `bin/voltar` volta à publicação anterior;
  - os modelos do serviço, do nginx e dos segredos ficam em `deploy/`, com o passo a passo da primeira implantação. (ADR-010)
- O SERPIA de produção fica no servidor do SINC e atende só o webchat: só na própria máquina, com o painel da equipe desligado e o código do SERP atualizado todo dia. (ADR-012)

ALTERADO
- Especificação v1.1: esclarecimentos de RN-CV-02, RN-CV-08 a RN-CV-11 e RN-IA-02 encontrados na construção do M1, sem mudar o que foi decidido.
- Especificação v1.2: RN-IA-05 ganha a barreira do webchat contra texto com WhatsApp ou telefone.
- Especificação v1.3: textos do Sidinho revisados pela Helena (5.7), encaminhamento por motivo com o resumo para o suporte (RN-CV-08), RN-IA-05 esclarecida, diretrizes de comunicação (RN-IA-06) e busca pelo protocolo na administração (RN-AD-03).
- Especificação v1.4: esclarecimentos do M4 na administração (RN-AD-01, RN-AD-03 a RN-AD-05), sem mudar o que foi decidido.
- Especificação v1.5: o Sidinho afirma o que o sistema faz, com segurança, sem narrar a busca (RN-IA-06).
- Saudação, demora, falha, indisponível, limites e avisos com os textos revisados. Todos os textos que a pessoa vê, inclusive as recusas da API, ficam na configuração (`Chat:Textos`). (QA-003)
- O webchat não sobe com uma IA configurada pela metade (sem endereço ou credencial), com endereço `http` fora da própria máquina ou com a IA simulada em produção.
- Quando falta informação, o Sidinho do SERP pergunta o que falta antes de encaminhar ao suporte. Num relato vago, ele primeiro entende a situação: o que a pessoa está fazendo, que tipo de nota, em que momento dá erro e qual mensagem aparece. Só depois procura a causa. Ele encaminha depois de duas perguntas sem resolver, ou quando o problema está fora do alcance dele. A mudança é no SERPIA; a pergunta aparece como resposta, sem o texto de encaminhamento. (RN-CV-06, RN-CV-08)
- Saudação, agradecimento e despedida ("Oi, bom dia!", "Obrigada, deu certo!") recebem do Sidinho do SERP uma resposta pronta, sem esperar a IA e sem encaminhar. A mudança é no SERPIA. (RN-CV-06)
- O Sidinho do SERP responde com segurança, como quem conhece o sistema: "A emissão da nota pode ser feita pela tela de Pedidos", e não "Encontrei o caminho de emissão da nota…". Se a resposta ainda narrar a busca, o SERPIA a reescreve antes de enviar. A mudança é no SERPIA. (RN-IA-06)
