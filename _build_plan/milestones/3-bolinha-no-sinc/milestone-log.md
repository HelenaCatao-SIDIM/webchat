# M3 — Bolinha no SINC: registro da entrega

Entregue em 09/12/2026, no repositório `sinc`, branch `claude/eloquent-turing-c59y3q` (commits `b18ab63` e `a29cdd8`). O webchat não precisou de código novo: a janela já aceitava ser aberta em quadro e já pedia o passe antes de vencer (M1).

Verificado no ERP de demonstração do SINC (`/demo/host?sistema=serp`), com o webchat e a IA simulada rodando na máquina. Veja "O que não foi verificado".

## O que há de novo no sistema

- No SINC Admin, em Configurações > Sidinho, uma aba por sistema com:
  - "Sidinho ligado neste sistema";
  - a distância da bolinha à borda de baixo (0 a 400 pixels, padrão 96), com prévia;
  - os clientes liberados, com "Liberar" (busca de clientes do sistema) e "Desligar" (com confirmação).
- Tudo começa desligado. A bolinha só aparece para um cliente liberado de um sistema ligado.
- Ligar, desligar, mudar a distância, liberar e desligar um cliente entram no registro de atividade do SINC.
- Sem o endereço ou o segredo do webchat no servidor do SINC, o Sidinho fica desligado em todos os clientes, e a tela do Admin diz o que falta.
- Na tela do ERP:
  - a bolinha fica no canto direito, acima do balão de atendimento, na altura configurada;
  - o primeiro clique carrega a janela do webchat logo acima da bolinha; antes disso, nada é pedido ao webchat;
  - clicar de novo na bolinha, ou em "minimizar" na janela, fecha a janela sem perder a conversa;
  - o X da bolinha (aparece ao passar o mouse; em tela de toque, sempre) esconde a bolinha e a janela até recarregar a página; ao recarregar, a conversa continua;
  - com o webchat fora do ar, a janela mostra "Estou indisponível no momento. Caso precise de ajuda, utilize o balão de atendimento no canto da tela."; o painel do SINC continua conectado e o contador do sino não muda;
  - quando a sessão do painel do SINC se encerra (12 horas), a bolinha e a janela somem.
- "Copiar resumo" funciona dentro do ERP, e "Enviar pelo WhatsApp" abre em outra aba.
- O cartão da pesquisa na tela do SINC espera enquanto a janela está aberta e, à direita, fica acima da bolinha.

## O que foi construído (SINC)

| Arquivo | Conteúdo |
|---|---|
| `db/migrate/20261209130000_create_sidinho_settings_and_clientes.rb` | Tabelas `sidinho_settings` (sistema, ligado, distância) e `sidinho_clientes` (sistema + `tenant_id`) |
| `app/models/sidinho_setting.rb`, `app/models/sidinho_cliente.rb` | Validações e padrões (desligado, 96 pixels) |
| `app/services/sidinho.rb` | Configuração (`WEBCHAT_URL`, `WEBCHAT_PASSE_SECRET`, com padrões de desenvolvimento e as recusas de produção), liberação e o passe do chat |
| `app/controllers/api/v1/ping_controller.rb` | O ping do painel traz `sidinho: { janela, distancia_inferior }` ou `null` |
| `app/controllers/api/v1/chat_passes_controller.rb` | `POST /api/v1/chat/passe`: 403 `sidinho_nao_liberado`, ou `{ passe, expira_em: 600 }` |
| `app/controllers/admin/sidinho_settings_controller.rb`, `sidinho_clientes_controller.rb` | Tela do Admin, liberar e desligar, registro de atividade |
| `app/frontend/pages/admin/sidinho_settings/index.tsx` | A tela do Admin, com o design system do SINC |
| `app/frontend/panel/Sidinho.tsx` | Bolinha, X, quadro (`allow="clipboard-write"`), protocolo com a janela e aviso de indisponível |
| `app/frontend/panel/useConnectivity.ts`, `Panel.tsx`, `SurveyPrompt.tsx` | O `sidinho` do ping, a bolinha no painel e a convivência com o cartão da pesquisa |
| `app/views/demo/host.html.erb`, `app/controllers/demo_controller.rb` | Balão de atendimento de mentira, `?tenant=` e registro do cliente ao abrir |
| `app/models/api_docs.rb` | Documentação da API no Admin: o ping e a rota do passe |

## O passe do chat

- JWT HS256, assinado com `WEBCHAT_PASSE_SECRET`, que é o mesmo `Passe:Segredo` do webchat, com 32 caracteres ou mais.
- Nunca é o segredo do token do painel: o SINC recusa o segredo se for igual.
- Campos: `iss` `sinc`, `aud` `webchat`, `sistema`, `tenant_id`, `external_user_id` (sempre texto), `iat`, `exp` (10 minutos) e `jti`.
- O nome da pessoa e o escopo do token do painel ficam no SINC.
- Em desenvolvimento e teste, o SINC usa `http://localhost:5090` e o segredo de `appsettings.Development.json` do webchat.

## Decisões tomadas na construção

Registradas no SINC (QA-053 e ADR-040 dele). Confirmadas pela Helena em 10/12/2026:
- O cartão da pesquisa na tela espera enquanto a janela do Sidinho está aberta e, à direita, sobe para ficar acima da bolinha. Sem isso, o cartão e a pílula dele cobriam a bolinha, porque os dois ficavam no mesmo canto e na mesma altura padrão.
- Só um tenant que o SINC já conhece (alguém dele já abriu o painel) pode ser liberado, escolhido na busca de clientes.
- A tela do Admin usa a permissão `sinc.admin`. Não há permissão própria do Sidinho.
- O `sistema` que vai no endereço da janela vem do token, não da configuração que o ERP escreve na página.

## Tamanho do `sinc.js`

| | Bytes | Compactado (gzip) |
|---|---|---|
| Antes | 450.866 | 131.067 |
| Depois | 456.194 | 132.584 |
| Diferença | +5.328 (+1,2%) | +1.517 |

Nenhuma dependência nova. O ícone da bolinha vem do `lucide-react`, que o painel já usa.

## Testes

- SINC, suíte Rails: 1.228 testes, 0 falhas. Novos testes:
  - `test/services/sidinho_test.rb`: configuração em desenvolvimento e em produção, liberação e campos do passe; o passe não confere com o segredo do painel;
  - `test/controllers/api/v1/chat_passes_controller_test.rb`: 401, 403, 200, identidade vinda do token, ping com e sem `sidinho`, webchat mal configurado;
  - `test/controllers/admin/sidinho_settings_controller_test.rb` e `sidinho_clientes_controller_test.rb`: tela, ligar e desligar, liberar e desligar, registro de atividade, permissão.
- SINC, testes de navegador: 60, 0 falhas, na rodada completa. Depois entrou o teste da sessão encerrada, e os 6 de `test/system/sidinho_test.rb` passaram de novo. Eles usam um webchat de mentira em outra porta, que fala o mesmo protocolo da janela. Cobrem:
  - sem liberação, a bolinha não aparece;
  - a altura configurada;
  - nada é pedido ao webchat antes do clique;
  - o passe com sistema, tenant e pessoa;
  - minimizar e o X;
  - webchat fora do ar;
  - desligar o cliente;
  - a sessão encerrada.
- Ponta a ponta, com Playwright, no SINC em desenvolvimento (porta 3000) e no webchat com a IA simulada (porta 5090):
  - zero pedidos ao webchat antes do clique;
  - bolinha a 24 px da direita e 96 px de baixo;
  - quadro com `allow="clipboard-write"`;
  - pergunta respondida;
  - "Copiar resumo" pôs o resumo na área de transferência dentro do ERP;
  - "Enviar pelo WhatsApp" com `target="_blank"`;
  - minimizar e reabrir;
  - X e recarga com a conversa de volta;
  - liberar um cliente pela tela do Admin, com o registro de atividade.

## O que não foi verificado

- A conversa na administração do webchat: depende do M4.
- A bolinha no SERP de um cliente de verdade, e se o SERP deixa abrir quadro de outro site (ADR-005): depende do M6.
- A janela com o SERPIA de verdade dentro do ERP. Aqui foi usada a IA simulada; o SERPIA foi verificado no M2, na página de teste.
- O cartão da pesquisa na tela acima da bolinha não foi visto no navegador. Só o código e os testes do painel passam por ele.

## Para ligar em produção (M6)

1. No servidor do SINC, configurar `WEBCHAT_URL` (https, sem caminho) e `WEBCHAT_PASSE_SECRET`, igual ao `Passe:Segredo` do webchat, no ambiente do `sinc-web`.
2. No webchat, conferir que `Janela:QuadroPermitidoEm` aceita as páginas dos ERPs (`https:`).
3. No SINC Admin, em Configurações > Sidinho: ligar o SERP e liberar o cliente do piloto.
