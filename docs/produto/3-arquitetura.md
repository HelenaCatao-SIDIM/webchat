# Arquitetura

O webchat é um serviço .NET 8 (ASP.NET Core) com banco PostgreSQL próprio, no mesmo servidor do SINC e no mesmo modelo do ReportS. A bolinha é desenhada pelo `sinc.js` do SINC; a janela do chat é uma página do webchat num quadro; a IA de cada sistema é um serviço à parte, chamado em segundo plano. Usuários e permissões são os da plataforma SIDIM. O porquê de cada escolha está no ADR citado.

## Visão geral

```mermaid
flowchart LR
  subgraph ERP["Página do ERP (SERP)"]
    SINCJS["sinc.js: painel + bolinha do Sidinho"]
    JANELA["Janela (quadro de webchat.sidim.com.br)"]
    FORTICS["Bolinha do Fortics"]
  end
  subgraph SRV["Servidor do SINC"]
    SINC["SINC (Rails)"]
    WEB["webchat-web (.NET 8)"]
    SERPIA["SERPIA (IA do SERP)"]
    PG[("PostgreSQL: sinc, plataforma, reports, webchat")]
  end
  ADMIN["Equipe da SIDIM (navegador)"]
  OPENAI["Provedor do modelo (OpenAI)"]

  SINCJS -- "ping (liberado?) e pedido do passe" --> SINC
  SINCJS -- "passe por postMessage" --> JANELA
  JANELA -- "perguntas e consulta curta, com o passe" --> WEB
  WEB -- "em segundo plano, com credencial" --> SERPIA
  SERPIA --> OPENAI
  ADMIN -- "login da plataforma" --> WEB
  SINC --- PG
  WEB --- PG
```

O SERPIA roda no mesmo servidor, só em `127.0.0.1:3300` e sem o painel da equipe (ADR-012). Se um dia for para outro servidor, o webchat só muda o endereço.

## Stack

| Camada | Tecnologia | ADR |
|---|---|---|
| Serviço | .NET 8, C# 12, ASP.NET Core, API em `/api/v1`, erros em ProblemDetails | ADR-001, ADR-002 |
| Banco | PostgreSQL (`webchat_production`), Entity Framework Core 8 + Npgsql | ADR-002, ADR-009 |
| Plataforma | Banco `plataforma` (do SINC), lido por um segundo contexto do EF, sem migrações | ADR-003 |
| Administração | Razor Pages sem JavaScript, login próprio com usuários da plataforma (senha bcrypt, conferida com BCrypt.Net-Next), cookie de sessão; chaves de proteção do ASP.NET Core no banco do webchat | ADR-002, ADR-003 |
| Janela do cliente | Página estática com JavaScript simples, num quadro dentro do Shadow DOM do painel | ADR-002, ADR-005 |
| Bolinha | `sinc.js` do SINC (React no Shadow DOM) | ADR-005, ADR-008 |
| Identidade de quem usa o ERP | Passe do chat (JWT HS256, segredo próprio), emitido pelo SINC | ADR-004 |
| Trabalho em segundo plano | Trabalhador do próprio serviço, fila no banco | ADR-006 |
| IA | Uma por sistema, contrato único; SERP → SERPIA | ADR-007 |
| Testes | xUnit, IA simulada | ADR-002 |
| Servidor | Linux, systemd (`webchat-web`, `127.0.0.1:3200`; SERPIA em `serpia-web`, `127.0.0.1:3300`), nginx, Let's Encrypt; `bin/deploy` e `bin/voltar`; modelos em `deploy/` | ADR-010, ADR-012 |

## Módulos e fronteiras

| Módulo | Pasta (`src/Webchat.Api/`) | Faz | Não faz |
|---|---|---|---|
| Passe | `Passe/` | Confere o passe, a chave geral e se o sistema tem IA (RN-BO-02, RN-IA-01) | Emitir passe (é do SINC; em desenvolvimento, a página de teste) |
| Conversas | `Conversas/` | Abre, retoma, encerra; grava mensagens e eventos; limites (capítulo 5); texto do encaminhamento pelo motivo e resumo para o suporte com o link do WhatsApp (`Encaminhamento.cs`, RN-CV-08, ADR-011) | Chamar a IA na requisição |
| Trabalhador da IA | `Trabalho/` | Pega perguntas pendentes, chama a IA, grava resposta, encaminhamento (texto de `Encaminhamento.Texto`) ou falha (ADR-006); encerra as conversas inativas | Escrever texto fora da configuração dos textos |
| Clientes de IA | `Ia/` | Um por sistema, no contrato do ADR-007: a IA simulada ou o cliente HTTP, com endereço e credencial da configuração; lê a resposta e descarta texto que cita WhatsApp ou telefone (RN-IA-05) | Guardar estado; tentar de novo sozinho (RN-IA-04) |
| Dados | `Dados/` | Contexto do EF, entidades e migrações do banco do webchat | Tocar no banco da plataforma |
| Plataforma | `Plataforma/` | Contexto do EF só de leitura (`PlataformaDbContext`, sem migrações; gravar lança erro); login e permissões (`AcessoDaSidim`); nomes de sistema, cliente e pessoa (`NomesDaPlataforma`); catálogo de permissões do webchat, gravado ao subir (`CatalogoDePermissoes`, ADR-003) | Criar ou alterar tabelas da plataforma; ler `sessions`; gravar fora de `permissions` |
| Administração | `Administracao/` (páginas em `Administracao/Paginas/`, estilo em `wwwroot/admin/`) | Login, cookie e conferência a cada página (`ConfiguracaoDaAdministracao`), limite de tentativas, lista com filtros e indicadores e detalhe com o caminho da IA (`ConsultaDeConversas`, `CaminhoDaIa`), textos da tela (`Exibicao`) (capítulo 7) | Editar ou apagar conversas (RN-AD-07) |
| Janela | `wwwroot/janela/` | Interface do cliente (capítulo 5) | Guardar o passe fora da memória |
| Página de teste | `HostDeTeste/` | Faz o papel do ERP com o `sinc.js`, só em desenvolvimento | Ser publicada |
| Implantação | `Implantacao/` | `--preparar` (`PreparacaoDaPublicacao`), rodado pelo `bin/deploy` com a publicação nova antes de ela entrar no ar. Confere a configuração e a plataforma (as tabelas e colunas que o contexto da plataforma lê, e a inclusão e alteração do catálogo em `permissions`). Aplica as migrações e grava o catálogo. Termina com código 0, ou 1 dizendo o que falta | Subir o serviço; criar ou alterar a plataforma |

Construído fora deste repositório:
- **SINC**: liberação por sistema e cliente e posição da bolinha no Admin; o Sidinho liberado na resposta de uma consulta que o painel já faz ao abrir; rota que emite o passe; bolinha, X, balão do erro e quadro no `sinc.js` (com `allow="clipboard-write"`, para o "Copiar resumo", ADR-011); segredo do passe; migração da plataforma aceitando o produto `webchat`; `PermissoesDoWebchatNaPlataforma`. Cada entrega atualiza a documentação do SINC.
- **SERPIA**: as mudanças do ADR-007, feitas no M2. O `POST /api/chat` exige `Authorization: Bearer` com `Webchat:Credencial` (sem ela configurada, recusa tudo), aceita o `contexto` e devolve o resultado inteiro. Para o webchat, todo encaminhamento vem com `necessitaIntervencaoHumana` e `motivoEncaminhamento`, e o texto nunca cita WhatsApp nem telefone: vem vazio ou só com a orientação (`Suporte:Webchat`). O tom segue as diretrizes de comunicação do Sidinho, e no canal do webchat o SERPIA fala como o Sidinho (RN-IA-06). Motivos: `xingamento`, `exaltacao`, `repeticao`, `pedido_de_suporte`, `andamento_de_demanda`, `juridico_comercial`, `medida_de_referencia`, `certificado_digital`, `extrato_bancario`, `nota_aguardando`, `filtro_nao_encontrado`, `baixa_confianca`, `linguagem_interna`, `resposta_fora_do_escopo`, `sem_sintese`, `indicado_na_analise` (o modelo marcou) e `contato_externo` (texto com contato apagado). Detalhes no `AGENTS.md` e no `README.md` do SERPIA.

## Persistência e dados

- Banco `webchat_production`: conversas, mensagens e eventos (Especificação 3, ADR-009). Migrações do EF em `src/Webchat.Api/Dados/Migracoes/`, aditivas em produção; backup antes de migração arriscada, como no SINC. Em produção, quem aplica é o `bin/deploy` (`--preparar`), antes de a publicação nova entrar no ar; o serviço não migra ao subir. Nomes de tabela e coluna em `snake_case`.
- Eventos só recebem inclusões: um gatilho no banco (`eventos_so_inclusao`) recusa UPDATE, DELETE e TRUNCATE. Índices de eventos por conversa e por tipo e horário.
- O banco garante as regras de contagem: uma conversa aberta por pessoa, sistema e cliente (índice único parcial `situacao = 'aberta'`); uma pergunta pendente por conversa (índice único parcial); chave de envio única por conversa. Valores fixos (situação, origem, tipo, remetente, avaliação, autor) têm `CHECK`, já com os da fase 2.
- Protocolo: sequência `conversas_protocolo_seq`, no formato `CH-000001`.
- Banco em UTC; tela no horário de Brasília.
- Nenhuma chave estrangeira cruza para a plataforma: sistema, `tenant_id` e `external_user_id` são valores simples.
- O resultado completo da IA (diagnóstico, passos, métricas) fica com a resposta, em JSON. A administração lê dele o caminho da IA e o custo (`metricas.custoEstimadoUsd`); o tempo de resposta é o `duracao_ms` que o webchat mede na chamada.
- Tabela `data_protection_keys` (M4): as chaves do ASP.NET Core Data Protection, que protegem o cookie e o antiforgery da administração. Ficam no banco para o cookie valer depois de reiniciar o serviço; são gravadas sem cifra, protegidas pelo acesso ao banco. Índice `ix_conversas_aberta_em` para a lista da administração.
- Os dois bancos não se juntam numa consulta: a lista busca as conversas no banco do webchat e depois, na plataforma, só os nomes dos sistemas, clientes e pessoas daquela página.

## Identidade e acesso

| Quem | Como entra | O que pode | ADR |
|---|---|---|---|
| Pessoa no ERP | Passe do chat no cabeçalho `Authorization` | Só a própria conversa (RN-CV-01) | ADR-004 |
| Usuário da SIDIM | E-mail e senha da plataforma; cookie `webchat_admin` (só HTTP, `Secure` fora do desenvolvimento, SameSite Lax, 12 horas sem uso). A cada página o webchat confere na plataforma: usuário ativo, a mesma senha (um carimbo do resumo da senha vai no cookie) e uma permissão `webchat.*` ativa; se não, volta ao login | O que as permissões `webchat.*` dão (RN-AD-02) | ADR-003 |
| Webchat → IA | `Authorization: Bearer <credencial>` por sistema, só pelo servidor | Perguntar | ADR-007 |
| Webchat → plataforma | Usuário de banco `webchat`, permissões aplicadas pelo SINC (`PermissoesDoWebchatNaPlataforma`, SINC ADR-041) | Ler cadastros; gravar o próprio catálogo | ADR-003 |

## Consistência, eventos e jobs

- Pergunta gravada e respondida na hora (202); a IA é chamada pelo trabalhador (ADR-006). A conversa é criada na primeira pergunta, com a saudação e o evento `aberta`.
- Toda alteração da conversa aberta trava a linha dela (`FOR UPDATE`): duas abas da mesma pessoa não criam duas perguntas pendentes. Duas abas criando a primeira conversa ao mesmo tempo: o índice único recusa a segunda, que tenta de novo uma vez e encontra a primeira.
- O trabalhador reserva uma pergunta por vez (`UPDATE ... WHERE id = (SELECT ... FOR UPDATE SKIP LOCKED)`), até `Trabalho:ChamadasSimultaneas` ao mesmo tempo, e é acordado na hora por um sinal em memória quando chega pergunta (sem sinal, olha o banco a cada 5 segundos).
- Ao iniciar o serviço: pendente há mais que o tempo limite da IA vira falha (motivo `reinicio`); as outras voltam para a fila. A cada minuto, pergunta em processamento além do tempo limite mais 60 segundos vira falha (motivo `sem_resposta`). Ao parar o serviço, a pergunta em andamento volta para a fila.
- Falha da IA grava o evento `ia_falhou` com o motivo: `fora_do_ar` (conexão recusada ou que não abre em 10 segundos), `credencial_recusada` (HTTP 401 ou 403), `erro` (outra resposta de erro da IA ou falha inesperada), `tempo_limite`, `resposta_invalida` (fora do contrato), `sem_ia`, `reinicio` ou `sem_resposta`. Quando a IA respondeu com erro HTTP, os dados do evento levam `status_http`.
- Texto da IA que cita WhatsApp ou telefone (o nome, o link `wa.me` ou número com DDD entre parênteses ou com o 55) não é mostrado: vale só o encaminhamento, com o motivo da IA ou `contato_externo`; o evento `ia_respondeu` leva `texto_descartado` e o resultado guardado continua como veio (RN-IA-05).
- Encerramento por inatividade (RN-CV-11): ao abrir a janela (só a conversa daquela pessoa) e por uma rotina a cada `Trabalho:MinutosEntreVarredurasDeInativas` (padrão 5). Conversa com pergunta pendente não é encerrada.

## Disponibilidade e recuperação

- Webchat fora do ar não afeta o SINC nem o ERP: a bolinha mostra o texto de indisponível (RN-BO-08).
- IA fora do ar: a pergunta falha e a pessoa tenta de novo (RN-CV-09).
- Chamada à IA (ADR-007): `POST` no `Endereco`, corpo `{ pergunta, historico: [{ papel, conteudo }], contexto: { sistema, tela?, erro? } }`, sem redirecionamento (a credencial não segue para outro endereço), conexão em até 10 segundos, resposta de até 4 MB; o tempo limite total é `Ias:<sistema>:TempoLimiteSegundos` (RN-IA-04).
- Chave geral desliga tudo na hora (RN-BO-02); a liberação no SINC desliga por sistema e cliente (RN-BO-01).
- Backup pela rotina noturna do servidor (ADR-010). Não há homologação (SINC QA-004): o piloto roda em produção com a liberação de um cliente só.

## Observabilidade

- Log sem o conteúdo das conversas: nunca o texto, a pergunta enviada à IA nem a resposta (ADR-002). Registra id da pergunta, duração, sistema, tamanho e se precisou de pessoa. De uma exceção da IA, só o tipo (a mensagem pode repetir a pergunta). Um teste roda o fluxo inteiro com o log em nível Debug e confere que nenhum texto aparece.
- A consulta curta da janela (ADR-006) não entra no log de aplicação: `Microsoft.AspNetCore` e `Microsoft.EntityFrameworkCore` ficam em Warning; `System.Net.Http.HttpClient` (chamadas à IA) também. A credencial da IA nunca vai para o log.
- Rota `GET /api/v1/saude` com a situação do banco, da plataforma (`ok`, `falha` ou `sem_configuracao`) e das IAs, sem dados de conversa. O `status` geral segue só o banco do webchat: a conversa funciona sem a plataforma.
- Administração no log: login aceito (só o id do usuário), recusado (sem o e-mail) e plataforma fora do ar (só o tipo do erro). Gravar o catálogo ao subir registra quantas permissões gravou ou o erro.
- Métricas do piloto vêm dos eventos, na administração (RN-AD-04).
- A preparação da publicação (`--preparar`) escreve no console o que conferiu, quantas migrações aplicou (e quais) e quantas permissões gravou. Numa falha, escreve o que falta na plataforma ou o tipo e a mensagem do erro, sem a senha da conexão.

## Arquivos e API

| Quem chama | Autenticação | Rotas |
|---|---|---|
| Janela | Passe do chat | As rotas de `/api/v1/conversa`, abaixo (fechadas no M1) |
| Monitoramento | Nenhuma | `GET /api/v1/saude` |
| Equipe da SIDIM | Cookie do webchat | Páginas da administração, abaixo (M4) |
| SINC (rota do SINC) | Token do painel | `POST /api/v1/chat/passe` no SINC (ADR-004; entregue no M3: segredo do passe em `WEBCHAT_PASSE_SECRET` e endereço do webchat em `WEBCHAT_URL` no servidor do SINC, decisão no ADR-040 do SINC) |
| Página de teste (só em desenvolvimento) | Nenhuma | `GET /dev/host`; `POST /dev/passe` |

### API da janela

Todas exigem `Authorization: Bearer <passe do chat>` e devolvem o **estado da janela**: `sistema` (`codigo`, `nome`), `saudacao`, `textos` (`falha`, `demora`, `indisponivel`, `falhaDeConexao`, `conviteDoResumo`, `botaoWhatsApp`, `botaoCopiar`, `resumoCopiado`, `copieManualmente`), `tamanhoMaximoMensagem`, `segundosParaAvisoDeDemora`, `consultaACadaMs` e `conversa` (vazia quando não há conversa aberta; senão `protocolo`, `aguardandoResposta` e `mensagens`, as últimas 200). Cada mensagem: `id`, `remetente`, `tipo`, `texto`, `enviadaEm` (UTC), `situacao` (das perguntas), `pendenteHaSegundos`, `podeTentarDeNovo`, `avaliavel`, `avaliacao` e `suporte` — só no último encaminhamento da conversa: `resumo` e `linkWhatsApp` (vazio sem `Chat:WhatsAppDoSuporte`), RN-CV-08 e ADR-011.

| Rota | Corpo | Sucesso | Recusas (`codigo`) |
|---|---|---|---|
| `GET /api/v1/conversa` | — | 200 | — |
| `POST /api/v1/conversa/mensagens` | `{ texto, chaveDeEnvio }` | 202 | 400 `texto_vazio`, `mensagem_grande`; 409 `pergunta_pendente`; 429 `muitas_perguntas` |
| `POST /api/v1/conversa/mensagens/{id}/avaliacao` | `{ avaliacao: "ajudou" \| "nao_ajudou" }` | 200 | 400 `avaliacao_invalida`; 404 `nao_encontrada`; 409 `nao_avaliavel`, `ja_avaliada` |
| `POST /api/v1/conversa/mensagens/{id}/tentar-de-novo` | — | 202 | 404 `nao_encontrada`; 409 `pergunta_pendente`, `nao_pode_tentar` |
| `POST /api/v1/conversa/nova` | — | 200 | 409 `pergunta_pendente` |

Em todas: 401 `passe_invalido` (sem passe, assinatura, emissor, público, algoritmo ou validade errados, ou sem sistema, cliente ou pessoa) e 503 `indisponivel` (chave geral desligada ou sistema sem IA).

Erros em ProblemDetails (`application/problem+json`): `detail` traz o texto que a janela mostra, em português, dizendo o que fazer; `codigo` diz qual recusa foi. A mesma chave de envio repetida devolve 202 sem criar outra pergunta. Avaliar de novo com o mesmo valor devolve 200 sem novo evento.

### Páginas da administração

| Rota | Faz |
|---|---|
| `GET /` | Leva a `/conversas` |
| `GET /entrar`, `POST /entrar` | Login (`email`, `senha`, antiforgery). Recusas: e-mail ou senha incorretos e usuário inativo têm a mesma mensagem; sem permissão do webchat; muitas tentativas; plataforma fora do ar ou não configurada. `?voltar=` só aceita caminho do próprio webchat; `?motivo=` (`sem_acesso`, `sessao_encerrada`, `indisponivel`) diz por que a sessão acabou |
| `POST /sair` | Encerra a sessão (antiforgery) |
| `GET /conversas` | Lista e indicadores. Filtros: `de`, `ate` (datas, no horário de Brasília), `sistema`, `cliente` (`sistema:tenant`), `origem`, `precisou=1`, `nao_ajudou=1`, `pagina`. `protocolo=` leva ao detalhe |
| `GET /conversas/{protocolo}` | Detalhe; protocolo fora do formato (`ch-16`) leva ao formato certo (`CH-000016`); sem a conversa, 404 |

Sem login, as páginas levam a `/entrar`. Os redirecionamentos levam só o caminho, sem esquema nem host, para valer atrás do nginx sem configurar cabeçalhos de proxy. Todas respondem com `Cache-Control: no-store` e CSP `default-src 'none'; style-src 'self'; img-src 'self'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'`.

### Mensagens entre o `sinc.js` e a janela

Por `postMessage`. A janela só aceita mensagens de quem a abriu (`event.source === window.parent`); o `sinc.js` só aceita as da origem do webchat. Nenhuma mensagem da janela leva dado, só pedidos.

| Direção | Mensagem | Quando |
|---|---|---|
| janela → `sinc.js` | `{ tipo: "webchat:pronta" }` | A janela carregou |
| janela → `sinc.js` | `{ tipo: "webchat:pedir-passe" }` | Sem passe, passe a menos de 60 segundos de vencer, ou depois de um 401 (uma vez) |
| janela → `sinc.js` | `{ tipo: "webchat:minimizar" }` | Botão de minimizar |
| `sinc.js` → janela | `{ tipo: "sinc:passe", passe }` | Resposta ao pedido do passe |
| `sinc.js` → janela | `{ tipo: "sinc:sem-passe" }` | O SINC recusou o passe; a janela mostra indisponível |
| `sinc.js` → janela | `{ tipo: "sinc:visivel", visivel }` | A janela foi aberta ou fechada; a consulta curta só roda com `visivel` |

A janela é aberta em `https://webchat.sidim.com.br/janela/?sistema=<codigo>&tema=claro|escuro`; o sistema que vale é o do passe. Sem resposta ao pedido do passe em 15 segundos, mostra indisponível.

### Configuração

`appsettings.json` com os padrões. `appsettings.Production.json` com a IA do SERP em produção: `Simulada` falso, `NomeDoSistema` SERP, `Endereco` `http://127.0.0.1:3300/api/chat` (ADR-012), `TempoLimiteSegundos` 200. Segredos por variável de ambiente (`Secao__Chave`; em produção, no `.env.local` do `webchat-web`, modelo em `deploy/webchat.env.exemplo`) ou `appsettings.Local.json` (fora do Git).

| Chave | Padrão | Para quê |
|---|---|---|
| `ConnectionStrings:Webchat` | — | Banco do webchat |
| `Banco:MigrarAoIniciar` | `false` (`true` em desenvolvimento) | Aplica as migrações ao subir |
| `Passe:Segredo` | — (segredo) | HS256 do passe; pelo menos 32 bytes; o serviço não sobe com o segredo de desenvolvimento fora do desenvolvimento |
| `Passe:Emissor`, `Passe:Publico` | `sinc`, `webchat` | Conferência do passe |
| `Chat:Ativo` | `true` | Chave geral (RN-BO-02) |
| `Chat:TamanhoMaximoMensagem`, `Chat:PerguntasPorHora`, `Chat:InatividadeMinutos`, `Chat:MensagensDeHistorico` | 1000, 20, 60, 10 | Limites (QA-004) |
| `Chat:SegundosParaAvisoDeDemora`, `Chat:ConsultaACadaMs` | 20, 2500 | Janela |
| `Chat:Textos:*` | Textos da Especificação | Todos os textos da janela e das recusas da API (Especificação 5.7), com `{sistema}` na saudação e `{limite}` na mensagem grande; `Chat:Textos:Encaminhamentos:*` (`Padrao`, `Atendente`, `Xingamento`, `Irritacao`, `Repeticao`, `Chamado`, `JuridicoComercial`, `Complemento`, RN-CV-08); `Chat:Textos:ResumoParaSuporte:*` (`Convite`, `BotaoWhatsApp`, `BotaoCopiar`, `Copiado`, `CopieManualmente` e `Modelo`, com `{sistema}`, `{protocolo}` e `{perguntas}`) |
| `Chat:WhatsAppDoSuporte` | `553197616899` | WhatsApp do suporte no resumo (ADR-011): só dígitos, com 55 e DDD; vazio, sem link (só "Copiar resumo"). O serviço não sobe com outro formato |
| `Ias:<sistema>:NomeDoSistema`, `Endereco`, `Credencial`, `TempoLimiteSegundos`, `Simulada`, `AtrasoSimuladoMs` | `TempoLimiteSegundos` 200 | Uma IA por sistema (ADR-007); `Credencial` é segredo (`Ias__serp__Credencial`). Conferida ao subir: IA de verdade precisa de `Endereco` `http` ou `https` completo e de `Credencial`; fora do desenvolvimento, `https` (ou na própria máquina) e credencial com 32 caracteres ou mais; IA simulada não sobe em produção |
| `Trabalho:Ativo`, `Trabalho:ChamadasSimultaneas`, `Trabalho:MinutosEntreVarredurasDeInativas` | `true`, 2, 5 | Trabalhador da IA |
| `Janela:QuadroPermitidoEm` | `https:` | `frame-ancestors` da janela |
| `ConnectionStrings:Plataforma` | — (segredo) | Banco `plataforma`, com o usuário `webchat` (ADR-003). Obrigatória em produção (o serviço não sobe sem ela); vazia em desenvolvimento, a administração mostra que a plataforma não está ligada e a conversa funciona |
| `Plataforma:RegistrarCatalogoAoIniciar` | `true` | Grava o catálogo de permissões do webchat na plataforma ao subir |
| `Administracao:HorasDeSessao`, `ConversasPorPagina`, `TentativasDeLogin`, `MinutosDeTentativas` | 12, 50, 10, 3 | Sessão sem uso, tamanho da página da lista, tentativas erradas de login por e-mail na janela de minutos (RN-AD-01, RN-AD-03) |

## Frontend

- Janela: página `/janela/` (`wwwroot/janela/`: `index.html`, `janela.css`, `janela.js` e `texto.js`, que separa os links `https` do texto), JavaScript simples sem framework, ES2017, só recursos do Safari anterior à 16.4; texto simples na conversa, montado com `textContent` (RN-CV-06); tema claro e escuro do painel por parâmetro (RN-CV-13); sem cookie; cache `no-cache`.
- Cabeçalhos: a janela tem CSP só com os arquivos do próprio webchat (`default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'`) e `frame-ancestors` de `Janela:QuadroPermitidoEm`. O resto do webchat tem `X-Frame-Options: DENY` e `frame-ancestors 'none'`. Todas as respostas têm `nosniff` e `Referrer-Policy: no-referrer`.
- Administração: Razor Pages sem JavaScript, `wwwroot/admin/admin.css` com as cores da janela (as do painel do SINC), claro e escuro pelo sistema operacional. Todo conteúdo de conversa vai codificado pelo Razor.
- Bolinha: no `sinc.js` (SINC), sem dependências novas; medir o tamanho do `sinc.js` antes e depois (`npm run build:panel` no SINC).

## Implantação e ambientes

- Produção no servidor do SINC, no modelo do ReportS (ADR-010): usuário `webchat`, `/var/www/webchat`, serviço `webchat-web` em `127.0.0.1:3200`, nginx em `webchat.sidim.com.br`, Let's Encrypt, banco `webchat_production`. O SERPIA, no mesmo servidor (ADR-012): usuário `serpia`, `/var/www/serpia`, serviço `serpia-web` em `127.0.0.1:3300`, sem nginx e com o painel desligado; código do SERP em `/var/lib/serpia/projeto`, atualizado todo dia pelo `serpia-projeto.timer`. Passo a passo da primeira implantação: `deploy/README.md`.
- Modelos em `deploy/`: `webchat-web.service` (systemd; o endereço vai em `Urls`, porque um `Urls` do appsettings passaria por cima de `ASPNETCORE_URLS`), `nginx/webchat.sidim.com.br.conf` (antes do certbot; corpo até 64 KB; sem `X-Frame-Options`, que o webchat já põe onde precisa), `sudoers/webchat-deploy` (o `webchat` só reinicia o próprio serviço) e `webchat.env.exemplo` (os segredos do `.env.local`, modo 600). Os do SERPIA ficam no `deploy/` do repositório dele.
- `bin/deploy`, rodado como `webchat`, faz nesta ordem:
  1. `git pull --ff-only` da `main` (`WEBCHAT_DEPLOY_RAMO` troca o ramo) e continua com o script que chegou;
  2. confere o `.env.local` (existe e tem modo 600);
  3. `dotnet publish` em `publicado.novo/`, sem servidores de compilação;
  4. `--preparar` na publicação nova, com o `.env.local` e `ASPNETCORE_ENVIRONMENT=Production`; se falhar, para ali e o serviço não muda;
  5. troca `publicado/` por `publicado.novo/`, guardando a anterior em `publicado.anterior/`;
  6. reinicia o `webchat-web`;
  7. espera a saúde com banco e plataforma `ok`;
  8. confere que o serviço escuta só em `127.0.0.1`.
  O `bin/voltar` põe a anterior de volta e reinicia; as migrações não voltam (são aditivas).
- Desenvolvimento: `dotnet run --project src/Webchat.Api` (`http://localhost:5090`), PostgreSQL local com os bancos `webchat_development` e, a partir do M4, `plataforma_development` (criado pelas migrações do SINC; o webchat entra com o usuário `webchat`, depois de `WEBCHAT_DATABASE_USER=webchat bin/rails plataforma:permissoes_webchat` no SINC; usuários e papéis de teste no SINC Admin), IA simulada, SERPIA simulado ou SERPIA local. O SERPIA local roda com `OPENAI_API_KEY`, `Projeto__Raiz` (uma cópia do SERP) e `Webchat__Credencial` (a mesma do webchat), na porta 5080. O SERPIA simulado (`dotnet run --project tools/SerpiaSimulada`, `http://localhost:5080`) tem o mesmo `POST /api/chat` do SERPIA, exige a credencial do webchat e responde com a IA simulada, imitando pedido de atendente e xingamento; para usá-lo, o `appsettings.Local.json` do webchat leva `Ias:serp` com `Simulada` falso, `Endereco` `http://localhost:5080/api/chat` e a mesma `Credencial` do `tools/SerpiaSimulada/appsettings.json`. A página de teste `http://localhost:5090/dev/host` faz o papel do ERP com o `sinc.js`: escolhe pessoa, cliente, sistema, tipo de passe e tema; a IA simulada aceita comandos na pergunta (`[lenta:N]`, `[erro]`, `[falha-uma-vez]`, `[pessoa]` (orientação com o motivo `certificado_digital`), `[pessoa-sem-texto]` (pedido de atendente), `[motivo:<motivo>]` (encaminhamento sem texto com o motivo dado, por exemplo `[motivo:xingamento]`), `[vazia]`, `[invalida]`, `[link]`).
- Testes: `dotnet test` cria um banco `webchat_test_<id>` pelas migrações e o apaga no fim (servidor em `WEBCHAT_TEST_DB`; padrão, o PostgreSQL local). Os testes da administração criam também um banco `plataforma_test_<id>`, com a estrutura de `tests/Webchat.Tests/Plataforma/estrutura.sql` (cópia do que as migrações do SINC criam), e um papel de banco com só as permissões de `permissoes-do-webchat.sql` (cópia de `PermissoesDoWebchatNaPlataforma`); por isso o usuário `webchat` do PostgreSQL local precisa de CREATEDB e CREATEROLE. Mudou a plataforma ou as permissões no SINC naquilo que o webchat usa: atualize as duas cópias. Nenhum teste chama uma IA de verdade: o cliente HTTP é testado contra um SERPIA falso, num servidor HTTP da própria máquina (`SerpiaFalsa`). Os testes do texto da janela rodam com `node --test tests/janela/*.test.mjs`.
- Ordem de publicação quando mais de um muda: SINC primeiro (permissões na plataforma), depois o SERPIA, depois o webchat.

## Status dos tópicos

| Tópico | Situação | Referência |
|---|---|---|
| Serviço próprio | Decidido | ADR-001 |
| Stack e banco | Decidido | ADR-002 |
| Usuários e permissões | Decidido; entregue no M4 | ADR-003 |
| Identidade de quem usa o ERP | Decidido | ADR-004 |
| Bolinha e janela | Decidido | ADR-005 |
| Fila e consulta curta | Decidido | ADR-006 |
| Contrato com as IAs | Decidido | ADR-007 |
| Abertura no erro | Decidido; regras do SERP a definir | ADR-008, QA-002 |
| Modelo de dados | Decidido | ADR-009 |
| Implantação | Decidido; preparado no M6 (falta implantar no servidor) | ADR-010, ADR-012 |
| Privacidade e LGPD | Fora do piloto | QA-005 |
| Atendimento humano em tempo real | Fase 2 | QA-006 |
