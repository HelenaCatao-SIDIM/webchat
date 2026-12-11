# Especificação Funcional e Regras de Negócio

Fonte oficial do comportamento do webchat e do Sidinho. Para o que é construído no SINC (bolinha, passe do chat, liberação, permissões na plataforma), esta Especificação diz o que a pessoa vê; a documentação do SINC registra como o SINC faz, no mesmo dia em que for construído. Substitui, para o chat, o capítulo 15 da branch `claude/pensive-cray-j6o6ok` do SINC (não mergeada) e as regras de `docs/origem/regras-assistente-v1.md`.

## Controle de versão

| Versão | Data | O que mudou |
|---|---|---|
| v1.5 | 11/12/2026 | RN-IA-06: o Sidinho afirma o que o sistema faz, com segurança, sem narrar a busca ("encontrei"), a pedido da Helena no piloto. A causa não confirmada continua dita como possibilidade. |
| v1.4 | 10/12/2026 | Esclarecimentos do M4, sem mudar o que foi decidido: a sessão da administração e o limite de tentativas de login, e a sessão encerrada quando a senha muda ou o usuário fica inativo no SINC (RN-AD-01); período padrão, busca pelo protocolo como a pessoa digitar e páginas da lista (RN-AD-03); como cada indicador é calculado (RN-AD-04); falhas e texto descartado no detalhe (RN-AD-05). |
| v1.3 | 09/12/2026 | Textos do Sidinho revisados pela Helena, todos na configuração (5.7, QA-003). Encaminhamento com texto por motivo e resumo para o suporte, com link do WhatsApp e "Copiar resumo" (RN-CV-08, ADR-011). RN-IA-05 esclarece que o WhatsApp vem do webchat, nunca da IA. Diretrizes de comunicação do Sidinho (RN-IA-06). A administração busca pelo protocolo (RN-AD-03). |
| v1.2 | 09/12/2026 | M2: se um texto da IA citar WhatsApp ou telefone, o webchat não o mostra e vale só o encaminhamento (RN-IA-05). |
| v1.1 | 09/12/2026 | Esclarecimentos do M1, sem mudar o que foi decidido: a conversa só é gravada na primeira pergunta (RN-CV-02); resposta da IA sem texto também encaminha (RN-CV-08); "Tentar de novo" só na última pergunta que falhou (RN-CV-09); o limite por hora conta perguntas novas e a mensagem recusada volta para a caixa (RN-CV-10); "Nova conversa" espera a resposta pendente e conversa esperando resposta não é encerrada por inatividade (RN-CV-11); o que vai no histórico para a IA (RN-IA-02); tipo da mensagem no modelo de dados (3). |
| v1.0 | 09/12/2026 | Criação a partir de `regras-assistente-v1.md`, do capítulo 15 da branch `claude/pensive-cray-j6o6ok` do SINC e das decisões de 09/12/2026 com a Helena: webchat como serviço próprio, bolinha flutuante com X, Sidinho, uma IA por sistema (SERPIA no SERP), abertura no erro, avaliação das respostas, administração com os usuários da plataforma, piloto sem atendente humano. |

## 1. Visão geral e escopo

O webchat é um serviço próprio (fora do SINC) que guarda as conversas, chama a IA do sistema de quem pergunta e mostra a janela do chat dentro do ERP. A bolinha que abre a janela é desenhada pelo `sinc.js`, que o ERP já carrega; o SINC decide em quais sistemas e clientes ela aparece e diz ao webchat quem é a pessoa (o passe do chat). Interfaces: a janela do cliente (dentro do ERP) e a administração (no endereço do webchat, para a equipe da SIDIM).

### Dentro do escopo atual

- Bolinha do Sidinho no ERP, liberada por sistema e por cliente no SINC Admin, com X para esconder (capítulo 4).
- Abertura automática da bolinha quando aparece um erro na tela, oferecendo explicar o erro (4.3).
- Conversa com o Sidinho, retomada ao reabrir, com avaliação "Isso ajudou?" em cada resposta (capítulo 5).
- Uma IA por sistema; no piloto, só o SERP, com o SERPIA (capítulo 6).
- Quando a IA diz que precisa de uma pessoa, o Sidinho orienta a procurar o suporte pelo balão de atendimento e oferece um resumo da conversa para enviar pelo WhatsApp do suporte ou colar no balão (RN-CV-08, ADR-011).
- Administração: login com os usuários da plataforma SIDIM, lista de conversas com indicadores e o caminho da IA em cada resposta (capítulo 7).

### Fora do escopo atual

- Atendente humano no webchat (fila, assumir, responder, anexos, encerrar, tabulação, SLA, horário): fase 2, QA-006.
- Substituir a bolinha do Fortics.
- Consultar tickets do SINC ou o banco do ERP.
- Outros ERPs além do SERP.
- Privacidade e LGPD, inclusive avisar que o Sidinho é uma IA: antes de ampliar além do piloto, QA-005.
- Pedir o telefone da pessoa e mandar a mensagem ao suporte pela API do WhatsApp: QA-007.
- Lista completa em 8.1.

## 2. Princípios e glossário

### Princípios

- A identidade de quem conversa vem sempre do passe emitido pelo SINC, nunca do que o navegador diz.
- Tudo o que aparece na conversa é texto simples; o que a IA devolve é dado, não código.
- Falha do chat nunca derruba nem altera o painel do SINC.
- O conteúdo das conversas não vai para o log.
- Os usuários da SIDIM e as pessoas dos ERPs são os da plataforma SIDIM (os mesmos do SINC e do ReportS), com as mesmas regras de acesso.

### Glossário

| Termo | Significado |
|---|---|
| Sidinho | O nome com que o assistente se apresenta na conversa. |
| Bolinha | O botão flutuante do Sidinho no canto da tela do ERP, desenhado pelo `sinc.js`. |
| Janela | A área da conversa, aberta pela bolinha. É uma página do webchat dentro de um quadro (iframe). |
| Bolinha do Fortics | O botão do webchat do Fortics que já existe nos ERPs. No piloto, as duas convivem. |
| Passe do chat | Credencial curta que o SINC emite para a janela, dizendo sistema, cliente e pessoa. Só o webchat a aceita. |
| Sistema | O ERP de origem (SERP, SCA, SE, Saúde), pelo código do cadastro `erp_systems` da plataforma. |
| Cliente (tenant) | A instalação do cliente naquele sistema (`tenant_id`), como no SINC. |
| Pessoa | Quem usa o ERP, identificada pelo `external_user_id`; na plataforma, um participante confirmado (`client_users`). |
| Usuário da SIDIM | Funcionário da SIDIM com login na plataforma (`users`), o mesmo do SINC e do ReportS. |
| Plataforma | O banco `plataforma`, comum ao SINC, ao ReportS e ao webchat, com sistemas, clientes, pessoas, usuários e permissões (SINC ADR-032). |
| IA do sistema | O serviço que responde as perguntas de um sistema. No SERP, o SERPIA (repositório `serpia`). |
| Caminho da IA | O que a IA fez para responder: classificação, confiança, passos, evidências, tempo e custo. Só a equipe vê. |
| Precisa de pessoa | Marca que a IA põe na resposta quando não resolveu e uma pessoa deve atender. |
| Protocolo | Número da conversa, com prefixo `CH-`, que nunca colide com os protocolos do Fortics. |
| Resumo para o suporte | Texto pronto com o sistema, o protocolo e as perguntas da pessoa, que ela envia ao suporte pelo WhatsApp ou cola no balão de atendimento (RN-CV-08). |

## 3. Modelo de dados

### Entidades (banco do webchat)

**Conversa**
- protocolo — `CH-` seguido de um número sequencial.
- sistema, cliente (`tenant_id`) e pessoa (`external_user_id`) — vindos do passe (RN-CV-01). Referências simples à plataforma, sem chave estrangeira.
- origem — `bolinha` (a pessoa clicou) ou `erro_na_tela` (começou pelo "Explicar", RN-BO-09).
- situação — `aberta` ou `encerrada`. Reservadas para a fase 2: `aguardando_atendente`, `com_atendente`.
- desfecho — `nova_conversa` (a pessoa começou outra) ou `inativa` (parada além do limite, RN-CV-11); vazio enquanto aberta.
- precisou de pessoa — sim quando alguma resposta veio marcada "precisa de pessoa" (RN-CV-08).
- área da tela e texto do erro — só nas conversas abertas por erro.
- aberta em, última mensagem em, encerrada em (UTC).

**Mensagem**
- conversa, remetente (`pessoa`, `sidinho` ou `sistema`; reservado para a fase 2: `atendente`), texto, enviada em (UTC).
- tipo — `saudacao`, `pergunta`, `resposta` (texto da IA) ou `encaminhamento` (texto do webchat, RN-CV-08). Saudação, resposta e encaminhamento aparecem como falas do Sidinho.
- chave de envio — gerada pela janela, para que o mesmo envio repetido não vire duas mensagens.
- situação da pergunta — `pendente`, `respondida` ou `falhou`.
- avaliação — `ajudou`, `nao_ajudou` ou vazio (só nas respostas do Sidinho).
- resultado da IA (só nas respostas) — classificação, confiança, precisa de pessoa e motivo, passos, evidências, métricas (tempo, tokens, custo estimado) e a revisão do código que a IA analisou.

**Evento** (só recebe inclusões, nunca alteração nem exclusão)
- conversa, tipo, horário (UTC), autor (pessoa, Sidinho, sistema ou usuário da SIDIM) e dados.
- Tipos do piloto: `aberta`, `pergunta_enviada`, `ia_respondeu`, `ia_falhou`, `precisa_de_pessoa`, `avaliada`, `encerrada`.
- Reservados para a fase 2: `transferida`, `assumida`, `atendente_respondeu`, `devolvida_ao_sidinho`, `reaberta`.

**Dado sensível**: o texto das mensagens e dos erros pode ter dado pessoal digitado ou mostrado na tela (paciente, aluno, CPF). Tratamento: QA-005.

### Lido da plataforma (sem alterar)

Sistemas (`erp_systems`), clientes (`customers`, `clients`), pessoas (`client_users`, só confirmadas), usuários da SIDIM (`users`), papéis e permissões (`roles`, `permissions`, `role_permissions`, `user_roles`). O webchat grava na plataforma só o próprio catálogo de permissões (`permissions`, produto `webchat`).

### No SINC (construído no SINC)

- Liberação do Sidinho: por sistema e por cliente, ligado ou desligado, e a distância da bolinha à borda de baixo, por sistema.

### Configuração do webchat

IA de cada sistema (endereço e credencial), limites (RN-CV-10), textos do Sidinho (5.7), o WhatsApp do suporte (RN-CV-08), a chave geral (RN-BO-02) e a sessão e o limite de tentativas da administração (RN-AD-01).

## 4. Bolinha no ERP

Construída no `sinc.js` e no SINC Admin. O webchat só serve a janela.

### 4.1 Liberação e exibição

- **RN-BO-01**: O Sidinho é liberado no SINC Admin por sistema e por cliente e nasce desligado. Sem liberação, a bolinha não aparece e o SINC recusa o passe do chat. Ligar e desligar entram no log de atividades do SINC.
- **RN-BO-02**: O webchat tem uma chave geral. Desligada, o webchat recusa todo passe e a janela mostra o texto de indisponível (5.7), mesmo com a liberação ligada no SINC.
- **RN-BO-03**: A bolinha só aparece com o painel do SINC montado e com sessão válida. A informação de que o Sidinho está liberado chega numa consulta que o painel já faz ao abrir; nenhuma consulta nova roda em segundo plano por causa do chat.
- **RN-BO-04**: A bolinha fica no canto de baixo à direita, acima da bolinha do Fortics. A distância da borda de baixo é configurada por sistema no SINC Admin (0 a 400 pixels, como o cartão da pesquisa, SINC RN-PQ-40), com um padrão que não cobre a bolinha do Fortics.
- **RN-BO-05**: A janela e o passe só são pedidos quando a pessoa clica na bolinha ou no "Explicar" (RN-BO-09). Antes disso, nada do webchat é carregado.

### 4.2 Abrir, fechar e esconder

- **RN-BO-06**: Clicar na bolinha abre a janela; clicar de novo, ou no botão de minimizar da janela, fecha a janela sem encerrar a conversa.
- **RN-BO-07**: A bolinha tem um X. O X esconde a bolinha e a janela até a página do ERP ser recarregada. A conversa continua aberta no webchat e volta quando a bolinha voltar. A única exceção é um erro na tela (4.3).
- **RN-BO-08**: Falha do chat (webchat fora do ar, passe recusado, janela que não carrega) nunca muda o estado de conexão do painel do SINC, o contador do sino nem mostra a tela de sessão expirada. A janela mostra o texto de indisponível.

### 4.3 Abertura no erro

- **RN-BO-09**: Quando o ERP mostra uma mensagem de erro na tela, a bolinha aparece, mesmo que esteja escondida pelo X, com o balão "Apareceu um erro nesta tela. Quer que eu te explique?" e os botões "Explicar" e fechar. Vale para qualquer erro que o ERP mostre, inclusive de campo obrigatório. "Explicar" abre a janela e começa a conversa com o erro (RN-CV-12).
- **RN-BO-10**: Fechar o balão só o fecha. Se o mesmo erro (ou outro) aparecer de novo, o balão aparece de novo. Se o balão já está na tela para aquele erro, não aparece um segundo. Com a janela aberta, a oferta aparece dentro da janela, acima da caixa de texto.
- **RN-BO-11**: Do ERP, o `sinc.js` lê só o texto da mensagem de erro (até 500 caracteres) e a área da tela (a mesma do SINC RN-PQ-39), nunca outro texto da página. No piloto, a detecção existe só para o SERP; como o SERP mostra os erros está na QA-002.

## 5. Conversa

A janela do cliente, servida pelo webchat. Textos do Sidinho: 5.7.

### 5.1 Quem conversa

- **RN-CV-01**: A conversa é de quem a abriu. Sistema, cliente e pessoa vêm do passe do chat emitido pelo SINC, nunca do pedido do navegador. Ninguém vê conversa de outra pessoa, nem do mesmo cliente; pedir a conversa de outra pessoa responde "não encontrada".
- **RN-CV-02**: Cada pessoa tem no máximo uma conversa aberta por sistema e cliente. Abrir a janela retoma a conversa aberta, com as mensagens anteriores; sem conversa aberta, começa uma nova com a saudação. A conversa só é gravada quando a pessoa envia a primeira pergunta: abrir a janela e fechar sem perguntar não cria conversa.
- **RN-CV-03**: A saudação ao começar pela bolinha é "Oi, eu sou o Sidinho, seu assistente virtual do <sistema>. Como posso te ajudar hoje?". O Sidinho se apresenta como assistente virtual e não diz que é uma IA no piloto (QA-005).

### 5.2 Perguntar e receber a resposta

- **RN-CV-04**: A mensagem enviada aparece na hora e o Sidinho mostra "digitando…" até a resposta. Enquanto ele responde, a caixa de texto fica bloqueada: uma pergunta por vez.
- **RN-CV-05**: A resposta pode levar alguns minutos. Depois de 20 segundos sem resposta, o "digitando…" vira "Ainda estou analisando sua pergunta. Isso pode levar um pouco mais de tempo.". Fechar a janela ou trocar de tela não perde a resposta: ela aparece quando a janela for aberta de novo.
- **RN-CV-06**: Tudo o que aparece na conversa é texto simples, com quebras de linha. Links só `https`, abertos em outra aba; outro endereço aparece como texto. Nada de HTML, imagem ou script vindo da IA ou da pessoa.
- **RN-CV-07**: Cada resposta do Sidinho com texto da IA tem "Isso ajudou?" com "Sim" e "Não". A pessoa avalia uma vez por resposta. Mensagens fixas (encaminhamento, falha, indisponível) não têm avaliação.

### 5.3 Quando o Sidinho não resolve

- **RN-CV-08**: Quando a resposta da IA vem marcada "precisa de pessoa", a janela mostra o texto da IA, quando ele orienta algo (por exemplo, como anexar o certificado), e logo depois o texto de encaminhamento do webchat. O texto depende do motivo que a IA informou:

  | Motivo da IA | Texto |
  |---|---|
  | `pedido_de_suporte` (a pessoa pediu atendente) | "Você pode falar diretamente com nossa equipe de suporte pelo balão de atendimento no canto da tela." |
  | `xingamento` | "Quero te ajudar a resolver essa situação. Para um atendimento mais direcionado, entre em contato com nossa equipe de suporte pelo balão de atendimento no canto da tela." |
  | `exaltacao` (irritação) | "Entendo sua frustração. Nossa equipe de suporte poderá analisar melhor a situação pelo balão de atendimento no canto da tela." |
  | `repeticao` (a mesma dúvida de novo) | "Percebi que sua dúvida ainda não foi esclarecida. Recomendo falar com nossa equipe de suporte pelo balão de atendimento no canto da tela." |
  | `andamento_de_demanda` (chamado ou ticket) | "Não tenho acesso ao andamento dos chamados. Você pode consultar nossa equipe de suporte pelo balão de atendimento no canto da tela." |
  | `juridico_comercial` | "Esse assunto precisa ser tratado pela nossa equipe responsável. Entre em contato pelo balão de atendimento no canto da tela." |
  | Outro motivo, depois de uma orientação da IA (complemento: o Sidinho ajudou e falta uma etapa da equipe) | "Para dar continuidade a esse procedimento, entre em contato com nossa equipe de suporte pelo balão de atendimento no canto da tela." |
  | Outro motivo, sem orientação da IA (padrão) | "Não tenho informações suficientes para te orientar com segurança. Nossa equipe de suporte pode te ajudar pelo balão de atendimento no canto da tela." |

  Resposta da IA sem texto e sem a marca também mostra o padrão (motivo `resposta_vazia`): a pessoa nunca fica sem resposta. Logo abaixo do encaminhamento, a janela oferece o resumo para o suporte: "Para não precisar explicar tudo de novo, envie este resumo para a nossa equipe:", com os botões "Enviar pelo WhatsApp" (abre o WhatsApp do suporte, em outra aba, com o resumo já escrito; a pessoa só envia) e "Copiar resumo" (para colar no balão de atendimento; ao copiar, "Resumo copiado. Cole na conversa com o suporte."; se o navegador não deixar copiar, o resumo aparece selecionado com "Selecione o texto abaixo e copie."). O resumo é montado pelo webchat, não pela IA: "Olá, vim do Sidinho, o assistente do <sistema>, e preciso de ajuda da equipe de suporte.", o protocolo e as perguntas da pessoa até ali, nas palavras dela (as últimas 20, cada uma com até 300 caracteres; o resumo tem até 1.500 caracteres e as perguntas mais antigas saem primeiro). O resumo aparece no máximo uma vez na conversa: só no último encaminhamento. Sem WhatsApp do suporte na configuração, só o "Copiar resumo". A conversa continua aberta e a pessoa pode seguir perguntando. A conversa fica marcada "precisou de pessoa", com o motivo que a IA informou. No piloto, nada é transferido e o webchat não pede o telefone da pessoa (QA-007): o atendimento humano é o do Fortics.
- **RN-CV-09**: Se a IA estiver fora do ar, passar do tempo limite (RN-IA-04) ou devolver erro, a janela mostra "Não consegui processar sua pergunta agora. Tente novamente em instantes." com o botão "Tentar de novo", que reenvia a mesma pergunta. O botão aparece só na última pergunta da conversa; se a pessoa já perguntou outra coisa depois, a falha fica na conversa sem o botão.

### 5.4 Limites e encerramento

- **RN-CV-10**: O servidor limita o tamanho da mensagem e quantas perguntas a pessoa faz por hora (padrão proposto: 1.000 caracteres e 20 perguntas, QA-004). Passou do limite, a mensagem é recusada com um texto que diz o que fazer ("Sua mensagem ultrapassou o limite de 1.000 caracteres. Resuma sua pergunta e envie novamente." ou "Você atingiu o limite temporário de mensagens. Tente novamente mais tarde."). O limite por hora conta as perguntas novas da pessoa naquele sistema e cliente; "Tentar de novo" não conta. A mensagem recusada volta para a caixa de texto, para a pessoa corrigir.
- **RN-CV-11**: A conversa é encerrada quando a pessoa clica em "Nova conversa" (desfecho `nova_conversa`) ou quando fica sem mensagem além do limite de inatividade (padrão proposto: 60 minutos, desfecho `inativa`, QA-004). Conversa encerrada não reabre; abrir a janela depois disso começa uma nova. Enquanto uma pergunta espera resposta, "Nova conversa" fica bloqueado e a conversa não é encerrada por inatividade.

### 5.5 Conversa aberta pelo erro

- **RN-CV-12**: Quando a pessoa clica em "Explicar" (RN-BO-09), a conversa começa com a mensagem da pessoa "Apareceu este erro na tela: "<texto do erro>". O que ele quer dizer?" e o Sidinho responde. A conversa tem origem `erro_na_tela` e guarda a área da tela e o texto do erro. Se já havia conversa aberta, a mensagem entra nela.

### 5.6 Aparência

- **RN-CV-13**: A janela segue o tema do painel do SINC (claro ou escuro), em português do Brasil, com título "Sidinho", botão de minimizar e "Nova conversa".

### 5.7 Textos do Sidinho

Revisados pela Helena em 09/12/2026 (QA-003). Todos ficam na configuração do webchat (`Chat:Textos`) e podem mudar sem nova versão. Seguem as diretrizes de RN-IA-06. Os encaminhamentos e o resumo estão em RN-CV-08.

| Onde aparece | Texto |
|---|---|
| Saudação (RN-CV-03) | "Oi, eu sou o Sidinho, seu assistente virtual do <sistema>. Como posso te ajudar hoje?" |
| Demora (RN-CV-05) | "Ainda estou analisando sua pergunta. Isso pode levar um pouco mais de tempo." |
| Falha da IA (RN-CV-09) | "Não consegui processar sua pergunta agora. Tente novamente em instantes." |
| Indisponível (RN-BO-02, RN-BO-08, RN-IA-01) | "Estou indisponível no momento. Caso precise de ajuda, utilize o balão de atendimento no canto da tela." |
| Mensagem grande (RN-CV-10) | "Sua mensagem ultrapassou o limite de <limite> caracteres. Resuma sua pergunta e envie novamente." |
| Perguntas por hora (RN-CV-10) | "Você atingiu o limite temporário de mensagens. Tente novamente mais tarde." |
| Enviar sem escrever | "Escreva sua pergunta antes de enviar." |
| Enviar com outra pergunta esperando resposta | "Aguarde a resposta anterior para enviar uma nova pergunta." |
| "Nova conversa" com pergunta esperando resposta | "Aguarde a resposta anterior para começar uma nova conversa." |
| Falha de rede na janela | "Não foi possível conectar ao Sidinho. Verifique sua conexão e tente novamente." |
| Passe recusado (a janela mostra indisponível; o texto fica na API) | "Não foi possível identificar seu usuário. Feche a janela e abra novamente." |
| "Tentar de novo" numa pergunta que não é a última que falhou | "Só a última pergunta sem resposta pode ser enviada de novo." |
| Avaliação com valor estranho | "Escolha Sim ou Não." |
| Avaliar mensagem que não é resposta da IA | "Essa mensagem não pode ser avaliada." |
| Avaliar de novo com outro valor | "Você já avaliou essa resposta." |
| Mensagem de outra pessoa | "Não encontramos essa mensagem na sua conversa." |

Ainda sem revisão (QA-003): a oferta no erro e a mensagem do "Explicar" (RN-BO-09, RN-CV-12, M5) e os textos do resumo para o suporte (RN-CV-08), propostos na construção.

## 6. Integração com as IAs

- **RN-IA-01**: Cada sistema tem a sua IA, configurada no webchat por código do sistema. No piloto, só o SERP, com o SERPIA. Passe de um sistema sem IA configurada é recusado e a janela mostra o texto de indisponível.
- **RN-IA-02**: O webchat chama a IA pelo servidor; o navegador nunca fala com ela. Manda só: a pergunta, as últimas mensagens da conversa (padrão 10, contando só as perguntas respondidas e os textos da IA; a saudação e o encaminhamento, que são textos do webchat, não vão), o sistema e, nas conversas abertas por erro, o texto do erro e a área da tela. Nunca manda o passe, o token do painel, o nome, o identificador da pessoa nem o cliente.
- **RN-IA-03**: A IA responde no formato do ADR-007: texto para a pessoa, classificação, confiança, se precisa de pessoa e o motivo, e o caminho (passos, evidências, métricas). O webchat guarda tudo e mostra à pessoa só o texto (RN-CV-06), seguido do encaminhamento quando precisa de pessoa (RN-CV-08).
- **RN-IA-04**: O webchat espera a IA até o tempo limite configurado (maior que o limite da própria IA; no SERPIA, 180 segundos). Não tenta de novo sozinho: quem tenta de novo é a pessoa (RN-CV-09).
- **RN-IA-05**: A IA nunca decide o que acontece na conversa além da marca "precisa de pessoa" e do motivo: não cita WhatsApp, telefone nem link de atendimento, não muda a situação da conversa e não pede ação na tela. O texto de encaminhamento, o resumo e o link do WhatsApp do suporte são do webchat, montados a partir da configuração (RN-CV-08, ADR-011), nunca do texto da IA. Se mesmo assim o texto da IA citar WhatsApp ou telefone, o webchat não mostra esse texto: aparece só o encaminhamento, como em "precisa de pessoa" sem orientação, com o motivo da IA ou `contato_externo`; o resultado completo continua guardado para a administração.
- **RN-IA-06**: O texto da IA segue as diretrizes de comunicação do Sidinho (Helena, 09/12/2026), que valem também para os textos do webchat (5.7): fala como o Sidinho e afirma o que o sistema faz, no presente e com segurança, começando pela resposta e sem narrar a busca ("A emissão da nota pode ser feita pela tela de Pedidos", e não "Encontrei o caminho de emissão da nota a partir de Pedidos"; Helena, 11/12/2026); usa a primeira pessoa quando fala de si; linguagem simples, cordial e profissional; não repreende o usuário nem o responsabiliza por falhas técnicas; não pede desculpas em excesso; não transmite insegurança quando a equipe de suporte faz parte do procedimento; não promete transferência, abertura de chamado nem ação que não consegue executar; não inventa informação para evitar encaminhar ao suporte (a segurança vale para o que o sistema faz: a causa não confirmada continua dita como possibilidade); evita exclamações, emojis e informalidade excessiva; diferencia as limitações do Sidinho das do sistema: não saber como fazer uma operação não autoriza dizer que o sistema não tem a funcionalidade. Depois de uma orientação útil, o encaminhamento não soa como se o Sidinho não tivesse ajudado (complemento, RN-CV-08).

## 7. Administração

No endereço do webchat, para os usuários da SIDIM.

- **RN-AD-01**: O login é com o e-mail e a senha da plataforma SIDIM, os mesmos do SINC e do ReportS. Usuário inativo não entra. Convite, troca e redefinição de senha continuam no SINC Admin. A sessão termina depois de 12 horas sem uso, em "Sair", e na próxima página depois que o usuário fica inativo ou a senha muda no SINC. Depois de 10 tentativas erradas com o mesmo e-mail em 3 minutos, o login pede para tentar de novo em alguns minutos.
- **RN-AD-02**: O acesso é por permissão da plataforma, como no SINC e no ReportS. No piloto há uma: `webchat.conversas` ("Ver as conversas do Sidinho e o caminho da IA"). O papel Administrador tem todas. Quem não tem nenhuma permissão do webchat não entra. A permissão é conferida a cada acesso: revogar no SINC Admin vale na hora. Para todos verem as conversas, basta dar a permissão a todos os papéis.
- **RN-AD-03**: A lista de conversas mostra, da mais recente para a mais antiga: protocolo, data, sistema, cliente, pessoa, origem, situação e desfecho, se precisou de pessoa e as avaliações. Filtros: período, sistema, cliente, origem, precisou de pessoa e avaliação "não ajudou"; busca pelo protocolo, que chega ao suporte no resumo (RN-CV-08). Só leitura. Sem período escolhido, a lista mostra os últimos 30 dias; as datas do filtro são dias inteiros no horário de Brasília. A busca aceita o protocolo como está no resumo (`CH-000123`) ou só o número (`123`, `ch-123`) e abre a conversa. A lista vem em páginas de 50.
- **RN-AD-04**: Acima da lista, indicadores do período filtrado: conversas, conversas abertas por erro, percentual de respostas avaliadas como "ajudou" (entre as avaliadas), percentual de conversas que precisaram de pessoa, tempo médio de resposta e custo estimado da IA. As avaliações contam as respostas e os encaminhamentos avaliados. O tempo de resposta é o que a IA levou para responder cada pergunta, medido pelo webchat. O custo é a soma do custo estimado que a IA informou em cada resposta, em dólares; resposta sem custo informado não soma.
- **RN-AD-05**: Ao abrir uma conversa: as mensagens em balões e, em cada resposta do Sidinho, o caminho da IA — classificação, confiança, motivo de "precisa de pessoa", passos (ferramenta, resumo e duração), evidências (arquivo e linhas), tempo, tokens e custo estimado — e a avaliação da pessoa. Pergunta sem resposta aparece com o motivo da falha. Quando a IA respondeu com um texto que citava WhatsApp ou telefone (RN-IA-05), o detalhe avisa que ele não foi mostrado à pessoa.
- **RN-AD-06**: Os nomes de sistema, cliente e pessoa vêm da plataforma; sem nome cadastrado, aparece o identificador.
- **RN-AD-07**: No piloto ninguém edita nem apaga conversa.

## 8. Fora do escopo atual e decisões em aberto

### 8.0 Escopo do MVP

| Item da matriz (aba 7) | Regras e trechos afetados | No MVP |
|---|---|---|
| Abertura no erro | RN-BO-09 a RN-BO-11, RN-CV-12 | Só no SERP |
| Quando o Sidinho não resolve | RN-CV-08 | Orienta a procurar o suporte pelo balão, com o resumo para enviar pelo WhatsApp ou colar; sem transferência |
| IA por sistema | RN-IA-01 | Só o SERP (SERPIA) |
| Atendente humano | Fase 2 (QA-006); tipos de evento e situações reservados em 3 | Fora |

### 8.1 Fora do escopo atual (backlog)

| Item | Observação |
|---|---|
| Atendente humano no webchat | Fila, assumir, responder, anexos, encerrar, tabulação, SLA, horário de atendimento. QA-006. |
| Substituir a bolinha do Fortics | Cliente a cliente, depois do atendente humano. |
| Consulta a tickets e atendimentos do SINC | Fase seguinte ao piloto. |
| Consulta ao banco do ERP | Depois da consulta ao SINC. |
| Outros ERPs (SE, SCA, Saúde) | Cada um com a sua IA e a sua detecção de erro. |
| Privacidade, LGPD e aviso de que é uma IA | Antes de ampliar além do piloto. QA-005. |
| Área da tela em toda pergunta | No piloto, só nas conversas abertas por erro. |
| "Mostrar na tela" (tutorial indicado pelo Sidinho) | Depende de decisão sobre a IA indicar tutoriais do SINC. |
| Anexos enviados pela pessoa | Fase 2. |
| Contador na bolinha e aviso no sino do SINC | Só faz sentido com atendente humano. |
| Pedir o telefone e mandar a mensagem ao suporte pela API do WhatsApp | QA-007. |
| Exportar conversas e relatórios | Depois do piloto. |
