# AGENTS

Webchat da SIDIM: o serviço do Sidinho, o chat com IA dentro dos ERPs. A documentação do produto está em `docs/produto/` (comece pelo `1-product-overview.md`).

## Estrutura (planejada; o M1 cria)

- `src/` — serviço .NET 8 (ASP.NET Core): API em `/api/v1`, trabalhador da IA, administração (Razor Pages) e a janela do cliente (`wwwroot`, JavaScript simples).
- `tests/` — xUnit, com a IA simulada.
- `deploy/` — modelos de serviço (systemd), nginx e `bin/deploy` (M6).
- `docs/produto/` — documentação do produto (8 documentos). `docs/origem/` — material de origem, só leitura.
- `_build_plan/` — prompts dos milestones e os registros de cada entrega (ver abaixo).

## Comandos (a partir do M1)

- Build: `dotnet build`
- Testes: `dotnet test`
- Rodar: `dotnet run --project src/<projeto da API>`

## Regras de construção

Identidade e segurança
- Quem usa o ERP é identificado só pelo passe do chat (ADR-004). Sistema, cliente e pessoa nunca vêm do corpo, da URL nem de outro cabeçalho. Conversa de outra pessoa responde 404.
- Tudo o que aparece na janela é texto simples. Nada de `innerHTML` com conteúdo da IA ou da pessoa; links só `https`, com `rel="noopener noreferrer"`; nenhuma imagem carregada sozinha.
- O navegador nunca fala com a IA. Endereço e credencial das IAs ficam em configuração, nunca no banco, no log ou numa resposta da API.
- Segredos nunca no repositório: variáveis de ambiente ou `appsettings.Local.json` (ignorado pelo Git).
- A administração não pode ser aberta em quadro; a `/janela` pode.

Plataforma (banco do SINC, comum ao SINC e ao ReportS)
- Nunca crie nem altere tabelas da plataforma. O contexto dela não tem migrações.
- Leia só o que `PermissoesDoWebchatNaPlataforma` (no SINC) concede; grave só o catálogo de permissões `webchat.*`.
- Pessoas dos ERPs: só participantes confirmados (`client_users` com `external_user_id`).
- Nenhuma chave estrangeira entre o banco do webchat e a plataforma.

Dados
- Migrações do banco do webchat aditivas em produção.
- Eventos só recebem inclusões: nada de UPDATE nem DELETE em eventos.
- Banco em UTC; tela no horário de Brasília. Protocolo com prefixo `CH-`.
- O conteúdo das conversas nunca vai para o log: nem o texto, nem a pergunta enviada à IA, nem a resposta. Só duração, situação e tamanho.

IA
- A IA é chamada só pelo trabalhador em segundo plano, nunca dentro de uma requisição web (ADR-006).
- Tempo limite e número de chamadas simultâneas finitos, em configuração.
- O webchat decide o texto de encaminhamento; a IA só marca "precisa de pessoa" e o motivo (ADR-007).
- Nenhum teste chama uma IA de verdade.

Janela e bolinha
- A janela usa só recursos do Safari anterior à 16.4 e não usa cookie.
- A consulta curta só roda com a janela aberta, visível e com pergunta pendente.
- Mudança no `sinc.js` é no repositório do SINC, com as regras e a documentação de lá.

Textos
- Português do Brasil, claro; botões com verbo; erros que dizem o que fazer; sem "com sucesso" e sem exclamação. Textos do Sidinho: Especificação 4 e 5 (QA-003).

## Documentação

- Todo commit atualiza `docs/produto/`: item no Changelog em "Não lançado"; linha no Controle de versão se mexer na Especificação; migração ou rota exige a Arquitetura no mesmo commit.
- Decisão técnica nova vira ADR (próximo número); dúvida vira QA.
- Mudança no SINC também atualiza a documentação do SINC.
- Nunca use `--no-verify`.

## _build_plan/

A pasta guarda os prompts dos milestones (`_build_plan/milestones/<N>-<slug>/prompt.md`) e o registro de cada entrega (`milestone-log.md`). É guia, não código: nada no sistema pode depender dela. A fonte oficial é `docs/produto/`.
