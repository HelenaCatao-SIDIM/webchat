# ADRs — Architecture Decision Records

## Método

Cada decisão técnica relevante vira um ADR: contexto → alternativas → decisão → motivação → consequências → o que não foi decidido → lacunas funcionais geradas. ADR aceito não é editado: esclarecimento entra como nota datada; mudança gera um ADR sucessor que diz o trecho que substitui. Códigos do SINC aparecem com o prefixo "SINC" (ex.: SINC ADR-032).

## Índice

| ADR | Título | Status | Data | Lacunas geradas |
|---|---|---|---|---|
| ADR-012 | SERPIA no servidor do SINC, só na própria máquina e sem o painel | Aceito | 10/12/2026 | nenhuma |
| ADR-011 | Encaminhamento com resumo pronto para o WhatsApp do suporte | Aceito | 09/12/2026 | nenhuma |
| ADR-010 | Implantação no servidor do SINC, no modelo do ReportS | Aceito | 09/12/2026 | nenhuma |
| ADR-009 | Conversa em tabelas próprias, com eventos que só se acrescentam | Aceito | 09/12/2026 | nenhuma |
| ADR-008 | Abertura no erro: o `sinc.js` observa as mensagens de erro do ERP | Aceito | 09/12/2026 | nenhuma |
| ADR-007 | Uma IA por sistema, com um contrato único | Aceito | 09/12/2026 | nenhuma |
| ADR-006 | A IA é chamada em segundo plano, com a fila no banco, e a resposta chega por consulta curta | Aceito | 09/12/2026 | nenhuma |
| ADR-005 | Bolinha no `sinc.js` e janela num quadro do webchat | Aceito | 09/12/2026 | nenhuma |
| ADR-004 | Passe do chat emitido pelo SINC, com segredo próprio | Aceito | 09/12/2026 | nenhuma |
| ADR-003 | Usuários e permissões da plataforma SIDIM, com login próprio | Aceito | 09/12/2026 | nenhuma |
| ADR-002 | .NET 8 e PostgreSQL, no padrão do servidor | Aceito | 09/12/2026 | nenhuma |
| ADR-001 | Webchat como serviço próprio, fora do SINC | Aceito | 09/12/2026 | nenhuma |

## Template

```
## ADR-NNN — <Título curto da decisão>
Status: Aceito · Data: dd/mm/aaaa · Substitui: <ADR-XXX, trecho> | Complementa: <ADR-XXX> | nenhum

Contexto: …
Alternativas consideradas
A. … — …
Decisão: …
Motivação: …
Consequências: …
Fora do MVP / Não decidido aqui: …
Seções da Especificação afetadas: …
Lacunas geradas: …
```

## ADR-001 — Webchat como serviço próprio, fora do SINC
Status: Aceito · Data: 09/12/2026 · Substitui: nenhum (no SINC, o plano da branch `claude/pensive-cray-j6o6ok` — SINC QA-052, SINC ADR-040 e SINC ADR-041 daquela branch — não foi mergeado e não vale)

Contexto: a SIDIM quer um chat com IA dentro dos ERPs, ligado pelo SINC, que no futuro também tenha atendimento humano. Um primeiro plano (branch do SINC, 09/12/2026) punha o chat dentro do Rails do SINC: tabelas no banco do SINC, job em fila própria e uma aba "Assistente" no painel. O SINC roda num servidor só, sem homologação (SINC QA-004), com 3 threads de jobs para notificações, lembretes e sincronizações, e cada resposta da IA pode levar até 3 minutos.

Alternativas consideradas
A. Dentro do SINC (o plano da branch) — reaproveita identidade, tickets e tutoriais, mas a demora da IA disputa threads e workers com o resto do SINC, e todo deploy do chat é um deploy do SINC.
B. Um helpdesk open source (Chatwoot) dono da conversa — SLA só na edição paga, mais um sistema grande (Rails, Sidekiq, Redis) no mesmo servidor e usuários duplicados (SINC ADR-040, alternativa C).
C. Serviço próprio, pequeno, com a bolinha no `sinc.js` — escolhida.

Decisão: o webchat é um serviço próprio, no repositório `webchat`, com banco próprio. O SINC continua dono da bolinha (no `sinc.js`), da liberação por sistema e cliente e da identidade de quem usa o ERP (o passe do chat, ADR-004). A IA de cada sistema é outro serviço (ADR-007).

Motivação: decisão da Helena em 09/12/2026. A demora da IA não pesa no SINC, o chat é publicado sem publicar o SINC, e o serviço pode crescer para o atendimento humano sem levar o SINC junto. Nada muda no ERP de destino, porque tudo chega pelo `sinc.js`.

Consequências:
- Três repositórios participam: `webchat`, `sinc` (bolinha, passe, liberação, permissões na plataforma) e `serpia` (a IA do SERP). Mudança no SINC também atualiza a documentação do SINC.
- O webchat não usa o token do painel do SINC; precisa do passe (ADR-004).
- Passa a haver dois lugares com "atendimentos": o espelho do Fortics no SINC e as conversas do webchat.

Fora do MVP / Não decidido aqui: o atendimento humano (QA-006); consultar o SINC ou o banco do ERP.

Seções da Especificação afetadas: 1, 4.
Lacunas geradas: nenhuma.

## ADR-002 — .NET 8 e PostgreSQL, no padrão do servidor
Status: Aceito · Data: 09/12/2026

Contexto: a equipe trabalha com .NET (o SERPIA, a IA do SERP, é .NET 8). O servidor do SINC é Linux, com PostgreSQL, rotina de backup noturna de todos os bancos (SINC ADR-036) e o ReportS rodando no mesmo modelo. A primeira ideia citava MySQL 8.

Alternativas consideradas
A. MySQL 8 — um segundo motor de banco na mesma máquina, com memória, backup e monitoramento à parte.
B. PostgreSQL, no mesmo servidor de banco do SINC e do ReportS — escolhida.

Decisão:
- .NET 8 e C# 12. API REST em ASP.NET Core, sob `/api/v1`, com erros em ProblemDetails.
- Entity Framework Core 8 com Npgsql. Banco próprio (`webchat_production`); as migrações do EF valem só para ele e são aditivas em produção. A plataforma é lida por um segundo contexto, sem migrações (ADR-003).
- Configuração em `appsettings.json` e variáveis de ambiente (`Secao__Chave`), como no SERPIA. Segredos nunca no repositório: variáveis de ambiente ou `appsettings.Local.json`, ignorado pelo Git.
- Interfaces servidas pelo próprio webchat: a administração em Razor Pages; a janela do cliente numa página estática com JavaScript simples, sem framework. Visual com as cores e fontes do painel do SINC, claro e escuro.
- Testes em xUnit, com a IA simulada; nenhum teste chama uma IA de verdade.
- Banco em UTC; tela no horário de Brasília.
- Log sem o conteúdo das conversas: nunca o texto da mensagem, a pergunta enviada à IA nem a resposta; só duração, situação e tamanho.

Motivação: stack que a equipe já usa e o mesmo banco do servidor; o backup noturno passa a cobrir o webchat sem mudança. A janela sem framework fica leve e funciona nos navegadores antigos que os ERPs ainda recebem.

Consequências:
- O servidor precisa do .NET 8 instalado (ADR-010).
- O EF não cria nem altera tabelas da plataforma.

Seções da Especificação afetadas: 3.
Lacunas geradas: nenhuma.

## ADR-003 — Usuários e permissões da plataforma SIDIM, com login próprio
Status: Aceito · Data: 09/12/2026 · Complementa: SINC ADR-032, SINC ADR-034, SINC ADR-035

Contexto: os usuários da SIDIM e as pessoas dos ERPs ficam no banco `plataforma`, comum ao SINC e ao ReportS (SINC ADR-032). Cada serviço tem login próprio com o mesmo e-mail e senha, acesso por permissões da plataforma e um usuário de banco com permissões por coluna aplicadas pelo SINC (SINC ADR-034 e SINC ADR-035). O webchat precisa de login para a administração e precisa dos nomes de sistemas, clientes e pessoas.

Alternativas consideradas
A. Entrar pelo SINC Admin, com um link de uso único — mecanismo novo, só do webchat, e o login dependeria do SINC no ar.
B. Usuários próprios no webchat — duas fontes para a mesma pessoa; revogar no SINC não valeria aqui.
C. Provedor de identidade externo — descartado na plataforma (SINC ADR-034, alternativa A).
D. A mesma regra do ReportS: login próprio contra a plataforma, permissões da plataforma e usuário de banco próprio — escolhida.

Decisão:
- Login com e-mail e senha da tabela `users` da plataforma (senha em bcrypt, como o SINC grava). Usuário com `active` falso não entra. Sessão em cookie próprio do webchat (seguro, só HTTP); o webchat não lê `sessions`.
- Permissões: papéis do usuário (`user_roles` → `roles` → `role_permissions` → `permissions` ativas); o papel protegido (Administrador) tem todas as ativas. Conferidas a cada requisição, para que revogar no SINC Admin valha na hora. Os escopos de sistema e de cliente de `user_roles` são ignorados, como no SINC, até a fase de permissões detalhadas.
- Catálogo do webchat declarado no código (no piloto: `webchat.conversas`, grupo "Webchat") e gravado na plataforma a cada publicação: código novo entra, descrição é atualizada, código que saiu fica inativo, nunca apagado; o catálogo de outro produto não é tocado.
- Usuário de banco `webchat` na plataforma, criado à mão uma vez. As permissões dele ficam no código do SINC (`PermissoesDoWebchatNaPlataforma`, aplicada pelo `bin/deploy` do SINC, como `PermissoesDoReportsNaPlataforma`): leitura de `erp_systems`, `users`, `roles`, `role_permissions`, `user_roles`, `permissions`, `customers`, `clients` e `client_users`; inserção (`codigo`, `produto`, `grupo`, `descricao`, `ativa`) e alteração (`grupo`, `descricao`, `ativa`, `updated_at`) em `permissions`; uso da sequência de `permissions`. Sem `sessions` e sem gravar usuários.
- No SINC, uma migração aditiva da plataforma inclui `webchat` entre os produtos aceitos em `permissions` (hoje o banco aceita só `plataforma`, `sinc` e `reports`).
- Pessoas: só participantes confirmados (`client_users` com `external_user_id`, SINC ADR-035).
- O deploy do webchat confere as tabelas e colunas da plataforma que ele usa e para se faltar alguma, como o do ReportS.

Motivação: pedido da Helena: o usuário do webchat é o mesmo do SINC e do ReportS e segue a mesma regra. Um cadastro só, revogação que vale em todos os serviços, e o banco limitando o que o webchat pode fazer na plataforma.

Consequências:
- Mudança do SINC na plataforma que mexa no que o webchat lê exige conferir o webchat antes (como já acontece com o ReportS, SINC ADR-032).
- Tabela ou coluna nova que o webchat precise ler exige uma linha em `PermissoesDoWebchatNaPlataforma`, no SINC, na mesma entrega.
- Para todos verem as conversas, a permissão `webchat.conversas` é dada a todos os papéis no SINC Admin.

Fora do MVP / Não decidido aqui: login único entre os serviços (portal, fase 5 do plano da plataforma); permissão de atendente (fase 2).

Seções da Especificação afetadas: 3, 7 (RN-AD-01, RN-AD-02, RN-AD-06).
Lacunas geradas: nenhuma.

## ADR-004 — Passe do chat emitido pelo SINC, com segredo próprio
Status: Aceito · Data: 09/12/2026

Contexto: a janela precisa provar ao webchat quem é a pessoa (sistema, cliente, `external_user_id`) sem que o webchat confie no navegador. O token do painel do SINC é um JWT HS256 com o segredo `sinc_jwt_secret`: quem conhece o segredo confere e também emite token de qualquer pessoa.

Alternativas consideradas
A. O webchat com o segredo do painel — um vazamento no webchat permitiria emitir tokens do SINC.
B. O SINC repassando cada mensagem ao webchat — o SINC ficaria esperando a IA, o que o ADR-001 evita.
C. Chave assimétrica (o SINC assina com a privada, o webchat confere com a pública) — melhor isolamento, mais peças para gerar e trocar chaves. Fica como evolução.
D. Passe próprio, assinado com um segredo que só o SINC e o webchat conhecem — escolhida.

Decisão:
- O painel pede o passe ao SINC (rota nova, autenticada pelo token do painel) quando a pessoa abre a janela ou clica em "Explicar". O SINC confere a liberação (RN-BO-01) e devolve o passe e o endereço da janela; sem liberação, recusa.
- O passe é um JWT HS256 assinado com um segredo próprio (diferente de `sinc_jwt_secret`), com sistema, `tenant_id`, `external_user_id`, emissor `sinc`, público `webchat` e validade de 10 minutos.
- O passe vai do `sinc.js` para a janela por mensagem entre janelas (`postMessage`, com a origem do webchat como destino), nunca na URL. A janela o manda no cabeçalho `Authorization` de cada chamada. Antes de vencer, a janela pede outro ao `sinc.js`, que pede ao SINC.
- O webchat confere assinatura, emissor, público e validade, a chave geral (RN-BO-02) e se o sistema tem IA (RN-IA-01).

Motivação: o webchat nunca vê o token do painel e não consegue emitir nada que o SINC aceite; o SINC só participa ao abrir a janela.

Consequências:
- O SINC ganha um segredo novo e uma rota; os dois serviços precisam do mesmo segredo.
- Desligar no SINC vale para os próximos passes; um passe já emitido vale até vencer (até 10 minutos). A chave geral do webchat vale na hora.

Fora do MVP / Não decidido aqui: chave assimétrica (alternativa C).

Seções da Especificação afetadas: 4.1, 5.1 (RN-BO-01, RN-BO-02, RN-CV-01).
Lacunas geradas: nenhuma.

## ADR-005 — Bolinha no `sinc.js` e janela num quadro do webchat
Status: Aceito · Data: 09/12/2026

Contexto: a bolinha precisa chegar ao ERP sem mudança no ERP, e o `sinc.js` já está em todas as páginas, num Shadow DOM, em arquivo único que todo ERP baixa (SINC ADR-007, SINC ADR-008 e SINC ADR-014). O que a IA devolve não pode rodar na página do ERP. Os ERPs ainda recebem Safari anterior à 16.4.

Alternativas consideradas
A. Janela desenhada no `sinc.js`, com o React do painel — reaproveita componentes, mas o conteúdo da IA ficaria na página do ERP, o `sinc.js` cresceria e cada mudança na janela seria um deploy do SINC.
B. Script do webchat injetado no Shadow DOM do painel — o mesmo risco de rodar na página do ERP.
C. A bolinha no `sinc.js` e a janela numa página do webchat, num quadro (iframe) — escolhida.

Decisão:
- O `sinc.js` desenha só a bolinha, o X, o balão do erro (ADR-008) e o quadro, dentro do Shadow DOM, sem dependências novas. A bolinha aparece quando a consulta que o painel já faz ao abrir diz que o Sidinho está liberado.
- A janela é uma página do webchat (`/janela`), aberta no quadro só quando a pessoa clica ou aceita explicar o erro. Recebe o tema do painel e o sistema por parâmetro e o passe por `postMessage` (ADR-004).
- As mensagens entre o `sinc.js` e a janela levam só pedidos (fechar, minimizar, pedir passe, texto do erro). O `sinc.js` só aceita mensagens da origem do webchat.
- A janela não usa cookie (navegadores bloqueiam cookie de terceiros em quadros); a identidade vai no cabeçalho.
- O webchat permite que `/janela` seja aberta em quadro por qualquer página `https`; a administração não pode ser aberta em quadro.
- A janela usa só recursos que o Safari anterior à 16.4 tem.

Motivação: o conteúdo da IA roda na origem do webchat, isolado do ERP; o CSS do ERP não afeta a janela; o `sinc.js` cresce pouco; a janela é publicada pelo webchat.

Consequências:
- O visual da janela não reaproveita os componentes React do painel; segue as mesmas cores e fontes.
- Se algum ERP bloquear quadros de outro site, a janela não abre ali. O webchat do Fortics já abre em quadro nos ERPs, então se espera que não aconteça; conferir no SERP no M3.

Seções da Especificação afetadas: 4, 5.6.
Lacunas geradas: nenhuma.

## ADR-006 — A IA é chamada em segundo plano, com a fila no banco, e a resposta chega por consulta curta
Status: Aceito · Data: 09/12/2026

Contexto: a IA leva de segundos a 3 minutos para responder (o SERPIA tem limite de 150 a 180 segundos). A pessoa pode fechar a janela ou trocar de tela enquanto espera. O servidor é único e passa pelo nginx.

Alternativas consideradas
A. Chamada que espera a IA — prende a conexão por minutos e perde a resposta se a pessoa sair.
B. Resposta em partes (SSE), como a tela do SERPIA — viável no .NET, mas a conexão longa passa pelo nginx e pelo quadro, e reconectar depois de trocar de tela complica.
C. WebSocket ou SignalR — mais peças; útil quando houver atendente humano.
D. Pergunta gravada na hora, IA chamada por um trabalhador em segundo plano, resposta lida por consulta curta — escolhida.

Decisão:
- Enviar uma pergunta grava a mensagem como pendente e responde na hora (202). A chave de envio gerada pela janela é única por conversa: o mesmo envio repetido não cria outra pergunta. Pergunta nova com outra pendente na conversa é recusada (409).
- Um trabalhador em segundo plano do próprio webchat pega as perguntas pendentes no banco (uma de cada vez por linha, `FOR UPDATE SKIP LOCKED`), até um número configurável ao mesmo tempo (padrão 2), chama a IA com tempo limite e grava a resposta ou a falha. Sem nova tentativa automática (RN-IA-04).
- Ao iniciar, pergunta pendente há mais tempo que o limite vira falha; as outras são retomadas.
- A janela consulta a conversa a cada 2 a 3 segundos só quando está aberta, visível e com pergunta pendente, e para quando a resposta chega ou a janela fecha. Nenhuma consulta roda com a janela fechada.

Motivação: requisições curtas, a resposta sobrevive à pessoa sair da tela e ao reinício do serviço, e não entra Redis nem fila externa.

Consequências:
- A resposta aparece até 3 segundos depois de pronta.
- O número de chamadas simultâneas à IA é limitado pelo webchat, o que também limita o custo.

Fora do MVP / Não decidido aqui: tempo real para o atendente humano (fase 2, reavaliar a alternativa C num ADR sucessor).

Seções da Especificação afetadas: 5.2, 5.3, 6.
Lacunas geradas: nenhuma.

## ADR-007 — Uma IA por sistema, com um contrato único
Status: Aceito · Data: 09/12/2026

Contexto: cada ERP terá uma IA própria, com o conhecimento daquele sistema. A do SERP já existe: o SERPIA (repositório `serpia`), em .NET 8, que investiga o código-fonte do SERP e devolve a resposta para a pessoa e um diagnóstico técnico (classificação, confiança, passos, evidências, métricas). Hoje ele não tem autenticação e, quando não resolve, manda o WhatsApp do suporte. A primeira ideia era a IA chamar uma API do webchat para passar a conversa a um atendente.

Alternativas consideradas
A. A IA chama o webchat para transferir — a IA precisaria conhecer o webchat e as conversas, e os dois serviços se chamariam um ao outro.
B. A IA devolve a marca "precisa de pessoa" e o motivo, e o webchat decide o que fazer — escolhida.

Decisão:
- No webchat, cada sistema tem a sua IA na configuração: endereço, credencial (segredo) e tempo limite. No piloto, `serp` → SERPIA.
- Chamada: `POST` no endereço configurado, com `Authorization: Bearer <credencial>` e o corpo `{ pergunta, historico: [{ papel, conteudo }], contexto: { sistema, tela?, erro? } }`. O `contexto` é opcional para a IA.
- Resposta: o formato do SERPIA (`ResultadoInvestigacao`): `resposta` (`respostaFuncional`, `classificacao`, `confianca`, `necessitaIntervencaoHumana`, `motivoEncaminhamento`, evidências e demais campos do diagnóstico), `passos`, `metricas`, `avisos` e `revisao`. O webchat guarda tudo.
- Mudanças no SERPIA para o piloto: (1) versionar a pasta `src/AgenteSuporte.Api/Projeto/` (o `.gitignore` tem `projeto/`, e o Git no Windows, sem diferenciar maiúscula, ignorou também a pasta do código: o repositório não compila a partir de um clone; trocar por `/projeto/`); (2) exigir a credencial do webchat; (3) devolver `motivoEncaminhamento` em todo encaminhamento (xingamento, exaltação, repetição, pedido de suporte, baixa confiança, jurídico ou comercial, andamento de demanda e os desvios fixos); (4) nos textos devolvidos ao webchat, não citar WhatsApp nem telefone: quando não há orientação, `respostaFuncional` vem vazia; (5) aceitar o `contexto`; (6) ficar acessível só ao webchat.
- Toda IA nova segue o mesmo contrato.

Motivação: a IA não precisa saber de conversa, atendente nem canal; o webchat decide o texto de encaminhamento e, na fase 2, a transferência. Trocar de IA ou acrescentar um ERP é configuração.

Consequências:
- O SERPIA muda no repositório dele (M2).
- Testes do webchat usam uma IA simulada que fala o mesmo contrato.

Fora do MVP / Não decidido aqui: IAs do SE, SCA e Saúde; consulta da IA ao SINC e ao banco do ERP.

Seções da Especificação afetadas: 5.3, 6.
Lacunas geradas: nenhuma.

Nota de 09/12/2026: no encaminhamento, a janela oferece o WhatsApp do suporte com um resumo montado pelo webchat (ADR-011). A IA continua sem citar WhatsApp nem telefone. O SERPIA passou a seguir as diretrizes de comunicação do Sidinho e recebe a identidade do Sidinho só no canal do webchat (RN-IA-06).

## ADR-008 — Abertura no erro: o `sinc.js` observa as mensagens de erro do ERP
Status: Aceito · Data: 09/12/2026

Contexto: a Helena quer que um erro na tela ofereça a explicação do Sidinho, sem mudança no ERP. Hoje o `sinc.js` só mexe na página do ERP nos tutoriais (SINC ADR-021) e no cartão da pesquisa (SINC ADR-030), por decisão registrada. Cada ERP mostra erro de um jeito.

Alternativas consideradas
A. O ERP avisar o `sinc.js` quando der erro — exige mudança em cada ERP.
B. Interceptar as chamadas de rede da página (trocar o `fetch` da página) — mexe no funcionamento do ERP e vê respostas inteiras, com dados.
C. Observar a página e reconhecer as mensagens de erro que o ERP mostra, com regras por sistema — escolhida.

Decisão:
- O `sinc.js` observa as mudanças da página (`MutationObserver`) e reconhece a mensagem de erro pelas regras do sistema (onde e como o ERP mostra o erro). No piloto, só o SERP (QA-002).
- Lê só o texto da mensagem de erro (até 500 caracteres) e a área da tela; nenhum outro texto da página.
- A observação só liga quando o Sidinho está liberado para aquele sistema e cliente.

Motivação: funciona sem mexer no ERP e sem ver os dados da página além da mensagem que a própria pessoa está vendo.

Consequências:
- Terceira exceção à regra de não tocar a página do ERP; precisa de ADR na documentação do SINC quando for construída (M5).
- Mudança no jeito de o ERP mostrar erro quebra a detecção daquele sistema; as regras ficam num lugar só, fáceis de ajustar.

Fora do MVP / Não decidido aqui: detecção no SE, SCA e Saúde.

Seções da Especificação afetadas: 4.3, 5.5.
Lacunas geradas: nenhuma.

## ADR-009 — Conversa em tabelas próprias, com eventos que só se acrescentam
Status: Aceito · Data: 09/12/2026 · Complementa: a ideia do SINC ADR-040 da branch `claude/pensive-cray-j6o6ok` do SINC, trazida para o webchat

Contexto: o piloto não tem atendente, fila nem SLA, mas o produto terá. Tempo de espera, de atendimento e de primeira resposta são contas sobre os horários dos eventos; se o piloto guardar só as mensagens, essas contas dependeriam de um passado que não foi registrado.

Alternativas consideradas
A. Guardar só conversas e mensagens — menos tabelas, mas sem o histórico do que aconteceu e quando.
B. Conversa, mensagem e evento, este só de inclusão — escolhida.

Decisão:
- Tabelas de conversas, mensagens e eventos no banco do webchat (Especificação 3). Os eventos só recebem inclusões (nunca alteração nem exclusão) e guardam tipo, horário (UTC), autor e dados.
- Tipos e situações da fase 2 ficam reservados desde já (Especificação 3).
- Referências à plataforma (sistema, cliente, pessoa) são valores simples, sem chave estrangeira.
- Protocolo próprio com prefixo `CH-`.
- Índices de eventos por conversa e por tipo e horário desde a primeira migração.

Motivação: o que é caro de refazer depois é o registro do que aconteceu e quando; a tela do atendente, o SLA e os relatórios podem esperar sem perder nada.

Consequências: a tabela de eventos cresce mais rápido que as outras.

Seções da Especificação afetadas: 3.
Lacunas geradas: nenhuma.

## ADR-010 — Implantação no servidor do SINC, no modelo do ReportS
Status: Aceito · Data: 09/12/2026 · Complementa: SINC ADR-036

Contexto: o webchat roda no mesmo servidor do SINC (Linux, systemd, nginx, PostgreSQL). O ReportS já roda ali com usuário, pasta, serviço, banco e certificado próprios (SINC ADR-036). O SERPIA pode rodar no mesmo servidor ou em outro, se o servidor ficar cheio (QA-001).

Alternativas consideradas
A. Rodar como o usuário `sinc` ou `ubuntu` — leria os segredos do SINC ou teria `sudo` (SINC ADR-036, alternativas A e B).
B. Usuário e serviço próprios, como o ReportS — escolhida.

Decisão:
- Usuário de sistema `webchat`, sem `sudo`, com direito só de reiniciar o próprio serviço. Código em `/var/www/webchat`; segredos em arquivo de ambiente (dono `webchat`, modo 600, fora do Git).
- Serviço `webchat-web` (systemd) em `127.0.0.1:3200`, atrás do nginx, em `webchat.sidim.com.br`, com certificado Let's Encrypt.
- .NET 8 instalado no servidor; a publicação compila no servidor (`git pull`, `dotnet publish`, migrações, reinício), num `bin/deploy` do webchat, rodado como `webchat` e depois do deploy do SINC quando os dois mudam juntos.
- Banco `webchat_production` (dono `webchat`) e acesso à plataforma pelo mesmo usuário de banco, com as permissões do ADR-003.
- Chave de deploy do GitHub própria, só leitura, só deste repositório.
- Backup: a rotina noturna do servidor já faz `pg_dump` de todo banco (SINC ADR-036), então `webchat_production` entra sem mudança.
- O SERPIA, no mesmo servidor, roda como serviço próprio só em `127.0.0.1`, sem nginx; em outro servidor, atrás de HTTPS. Nos dois casos, o webchat usa a credencial do ADR-007.

Motivação: o modelo que já funciona no servidor, com um usuário sem privilégios limitando o estrago de uma falha.

Consequências:
- O backup noturno não guarda a configuração do servidor nem os segredos do webchat (como no ReportS, SINC QA-032).
- O SERPIA no mesmo servidor disputa memória com o SINC, o ReportS e o banco (QA-001).

Fora do MVP / Não decidido aqui: onde o SERPIA roda (QA-001).

Seções da Especificação afetadas: nenhuma.
Lacunas geradas: nenhuma.

## ADR-011 — Encaminhamento com resumo pronto para o WhatsApp do suporte
Status: Aceito · Data: 09/12/2026 · Complementa: ADR-007

Contexto: no piloto não há atendente no webchat (QA-006). Quando o Sidinho encaminha, a pessoa vai ao balão do Fortics e precisa explicar de novo o que já perguntou. A IA não pode citar WhatsApp nem telefone (ADR-007, RN-IA-05). A primeira proposta da Helena era pedir o telefone da pessoa, guardar na plataforma e mandar a mensagem ao suporte pela API do WhatsApp.

Alternativas consideradas
A. Só o texto que manda ao balão (como no M2) — a pessoa explica tudo de novo e tende a desistir.
B. Pedir o telefone e mandar pela API do WhatsApp — exige ler e gravar o telefone na plataforma (outra integração com o SINC), validar o formato e integrar a API do Fortics; fica para depois (QA-007).
C. O webchat monta um resumo e oferece o link do WhatsApp do suporte com o resumo escrito, mais o botão de copiar para o balão — escolhida.

Decisão:
- O número do WhatsApp do suporte fica em `Chat:WhatsAppDoSuporte` (só dígitos, com 55 e DDD; o webchat não sobe com outro formato). Vazio, a janela oferece só o "Copiar resumo".
- O resumo é montado pelo webchat a partir de `Chat:Textos:ResumoParaSuporte:Modelo`, com o nome do sistema, o protocolo e as perguntas da pessoa antes do encaminhamento, nas palavras dela (as últimas 20, cada uma com até 300 caracteres e espaços juntados; até 1.500 caracteres, saindo primeiro as mais antigas). Nada do texto da IA nem do caminho da IA entra no resumo.
- O estado da janela leva `suporte` (`resumo`, `linkWhatsApp`) só no último encaminhamento da conversa: o resumo aparece no máximo uma vez.
- O link é `https://wa.me/<número>?text=<resumo>`; a janela só o mostra se começar com `https://wa.me/`, em outra aba, com `rel="noopener noreferrer"`.
- "Copiar resumo" usa a área de transferência do navegador; se ela recusar (quadro sem permissão, navegador antigo), tenta a cópia pela seleção e, por fim, mostra o resumo selecionado para a pessoa copiar. O quadro da janela no `sinc.js` precisa de `allow="clipboard-write"` (M3); a página de teste já tem.
- O texto da IA continua sem WhatsApp nem telefone (RN-IA-05): o link vem da configuração do webchat.

Motivação: a pessoa não precisa explicar de novo e escolhe o canal; o webchat não pede nem guarda telefone e não toca na plataforma; o suporte encontra a conversa pelo protocolo.

Consequências:
- O resumo sai pelo WhatsApp da própria pessoa, quando ela decide enviar. Leva o que ela escreveu, que pode ter dado pessoal (QA-005).
- O suporte precisa achar a conversa pelo protocolo: a administração busca pelo protocolo (RN-AD-03, M4).
- No computador, o `wa.me` abre o WhatsApp Web ou o aplicativo; sem WhatsApp, resta o "Copiar resumo".
- Trocar o número é configuração.

Fora do MVP / Não decidido aqui: pedir o telefone e mandar pela API do WhatsApp (QA-007); transferência para atendente (QA-006).

Seções da Especificação afetadas: 1, 2, 3, 5.3, 5.7, 6, 7, 8.
Lacunas geradas: nenhuma.

## ADR-012 — SERPIA no servidor do SINC, só na própria máquina e sem o painel
Status: Aceito · Data: 10/12/2026 · Complementa: ADR-010, ADR-007

Contexto: o ADR-010 deixou em aberto onde o SERPIA roda em produção (QA-001). O SERPIA é um serviço .NET 8 que lê uma cópia do código do SERP (no Azure DevOps) e chama o modelo da OpenAI. Além do `POST /api/chat` do webchat, ele tem um painel da equipe (a página `/` e as rotas `/api/conversas` e `/api/projeto`) sem login. O `appsettings.json` dele escuta em `http://+:8080`, ou seja, em todos os endereços.

Alternativas consideradas
A. Outro servidor, atrás de HTTPS — mais um servidor e um certificado para manter, e a credencial e as perguntas passam pela rede. Fica para quando o servidor do SINC não aguentar.
B. No servidor do SINC, como serviço próprio, só em `127.0.0.1`, sem nginx — escolhida pela Helena em 10/12/2026.

Decisão:
- Usuário de sistema `serpia`, sem `sudo`, com direito só de reiniciar o próprio serviço (`/etc/sudoers.d/serpia-deploy`). Código em `/var/www/serpia` (clone do repositório do SERPIA, com chave de deploy só de leitura); segredos em `/var/www/serpia/.env.local` (dono `serpia`, modo 600, fora do Git).
- Serviço `serpia-web` (systemd) em `127.0.0.1:3300`, sem nginx e sem certificado. Só o webchat, na mesma máquina, chama o SERPIA: `Ias:serp:Endereco` é `http://127.0.0.1:3300/api/chat`, no `appsettings.Production.json` do webchat. O serviço fixa o endereço em `Urls`, porque o `appsettings.json` do SERPIA passa por cima de `ASPNETCORE_URLS`; o do webchat faz igual.
- Painel desligado (`Painel__Habilitado=false`): só `POST /api/chat` (com a credencial do webchat, ADR-007) e `GET /api/saude` respondem. A página, os arquivos e as outras rotas respondem 404, e a gravação das conversas do painel fica desligada.
- O código do SERP fica em `/var/lib/serpia/projeto` e é atualizado uma vez por dia, de madrugada, pelo `serpia-projeto.timer`, com o `scripts/sync-projeto.sh` do SERPIA. O SERPIA percebe a revisão nova e reindexa sem reiniciar. O repositório e o ramo ficam em `SERP_REPOSITORIO` e `SERP_BRANCH`, no `.env.local`; o usuário `serpia` lê o Azure DevOps com acesso só de leitura.
- `bin/deploy` do SERPIA, rodado como `serpia`, publica numa pasta nova e troca com a anterior, reinicia e confere três coisas: a saúde, que o serviço escuta só em `127.0.0.1` e que o painel está fechado com o chat exigindo a credencial. `bin/voltar` volta a publicação anterior. O webchat ganhou os mesmos `bin/deploy` e `bin/voltar` (ADR-010).
- Ordem de publicação quando todos mudam: SINC, SERPIA, webchat.

Motivação: não exige servidor novo; a credencial e as perguntas não saem da máquina; o painel sem login fica fora de alcance, sem precisar construir login para ele.

Consequências:
- O SERPIA disputa memória com o SINC, o ReportS, o webchat e o PostgreSQL, com o índice do código do SERP em memória. Se faltar, um ADR sucessor leva o SERPIA para outro servidor (alternativa A); o webchat só muda o endereço (`https`) e a credencial continua.
- O painel da equipe do SERPIA não existe em produção: os testes de pergunta continuam no SERPIA local.
- O backup noturno não guarda nada do SERPIA, que não tem banco em produção. A configuração e os segredos ficam só no servidor, como os do webchat.
- A cópia do código do SERP pode estar até um dia atrasada em relação ao ramo configurado.
- O servidor precisa alcançar o provedor do modelo (`api.openai.com`) e o Azure DevOps.

Fora do MVP / Não decidido aqui: o ramo do SERP e o tipo de acesso ao Azure DevOps; os preços do modelo para o custo estimado (`Agente__Preco__*`, zero até alguém preencher); acompanhamento da memória do servidor.

Seções da Especificação afetadas: nenhuma.
Lacunas geradas: nenhuma.

Nota de 10/12/2026: a Helena decidiu o acesso ao Azure DevOps por um token pessoal só de leitura (Code: Read). O token fica no arquivo de credenciais do git do usuário `serpia` (`/var/www/serpia/.git-credentials`, modo 600). `SERP_REPOSITORIO` leva só a URL `https`, sem usuário nem token, para o token não ir ao log do `serpia-projeto`, à lista de processos nem ao `.git/config` da cópia. O token vence: trocar é refazer o arquivo (`deploy/README.md`, passo 5). Continuam em aberto o ramo do SERP e os preços do modelo.
