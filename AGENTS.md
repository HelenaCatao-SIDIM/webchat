# AGENTS

Webchat da SIDIM: o serviço do Sidinho, o chat com IA dentro dos ERPs. A documentação do produto está em `docs/produto/` (comece pelo `1-product-overview.md`).

## Estrutura

- `src/Webchat.Api/` — serviço .NET 8 (ASP.NET Core), um projeto só:
  - `Passe/` conferência do passe do chat; `Conversas/` regras e rotas da janela (`/api/v1/conversa`); `Trabalho/` trabalhador da IA e encerramento por inatividade; `Ia/` contrato com as IAs, cliente HTTP, IA simulada e catálogo; `Dados/` contexto do EF, entidades e `Migracoes/`; `Configuracao/` opções; `Dominio/` valores gravados no banco; `Seguranca/` cabeçalhos; `Saude/` `GET /api/v1/saude`; `Implantacao/` o `--preparar` do `bin/deploy`.
  - `wwwroot/janela/` — a janela do cliente (HTML, CSS e JavaScript simples).
  - `HostDeTeste/` — página que faz o papel do ERP com o `sinc.js`, em `/dev/host`, só em desenvolvimento; não é publicada.
  - `Plataforma/` contexto só de leitura do banco `plataforma` do SINC, login e permissões, nomes e o catálogo `webchat.*`; `Administracao/` login, cookie, lista, indicadores e detalhe, com as Razor Pages em `Administracao/Paginas/` e o estilo em `wwwroot/admin/`.
- `tests/Webchat.Tests/` — xUnit com o serviço inteiro em memória (WebApplicationFactory) sobre um PostgreSQL de verdade, com a IA simulada ou um SERPIA falso num servidor HTTP local (`Infra/SerpiaFalsa.cs`). A plataforma dos testes (`Infra/PlataformaDeTeste.cs`) é criada de `Plataforma/estrutura.sql` e acessada com só as permissões de `Plataforma/permissoes-do-webchat.sql`, cópias do SINC. `tests/janela/` — testes do texto da janela (Node).
- `tools/SerpiaSimulada/` — SERPIA simulado para desenvolvimento: o `POST /api/chat` do SERPIA, com a credencial do webchat, respondido pela IA simulada. Nunca é publicado.
- `deploy/` — modelos do serviço (systemd), do nginx, do sudoers e do `.env.local` de produção, com o passo a passo da implantação (`deploy/README.md`, ADR-010 e ADR-012). `bin/deploy` e `bin/voltar` — publicação no servidor, rodados como o usuário `webchat`.
- `docs/produto/` — documentação do produto (8 documentos). `docs/origem/` — material de origem, só leitura.
- `_build_plan/` — prompts dos milestones e os registros de cada entrega (ver abaixo).

## Comandos

- Banco local: PostgreSQL com o usuário `webchat` (senha `webchat`, com CREATEDB e CREATEROLE: os testes criam um papel de banco para a plataforma) e o banco `webchat_development`. As migrações rodam sozinhas ao subir em desenvolvimento.
- Plataforma local (administração): o banco `plataforma_development`, criado pelas migrações do SINC, com as permissões do usuário `webchat` aplicadas no SINC (`WEBCHAT_DATABASE_USER=webchat bin/rails plataforma:permissoes_webchat`). Entre em `http://localhost:5090/entrar` com um usuário do SINC que tenha `webchat.conversas` ou o papel Administrador.
- Build: `dotnet build`
- Testes: `dotnet test` (cria e apaga um banco `webchat_test_<id>`; outro servidor em `WEBCHAT_TEST_DB`) e `node --test tests/janela/*.test.mjs`
- Rodar: `dotnet run --project src/Webchat.Api` e abrir `http://localhost:5090/dev/host`
- SERPIA simulado: `dotnet run --project tools/SerpiaSimulada` (`http://localhost:5080`) e, no `appsettings.Local.json` do webchat, `Ias:serp` com `Simulada` falso, `Endereco` `http://localhost:5080/api/chat` e a `Credencial` de `tools/SerpiaSimulada/appsettings.json`. O SERPIA de verdade usa o mesmo endereço e roda com `OPENAI_API_KEY`, `Projeto__Raiz` (uma cópia do SERP) e `Webchat__Credencial` (a mesma credencial).
- Nova migração: `dotnet tool restore` uma vez, depois `dotnet tool run dotnet-ef migrations add <Nome> --project src/Webchat.Api --output-dir Dados/Migracoes --context WebchatDbContext` (o `--context` é obrigatório: há também o contexto da plataforma, que nunca tem migrações)
- Preparar uma publicação (o `bin/deploy` faz isso): `dotnet Webchat.Api.dll --preparar`, na pasta publicada, com os segredos no ambiente. Confere a configuração e a plataforma, migra e grava o catálogo, sem subir o serviço; termina com 0 ou com 1 e o motivo.
- Segredos locais em `src/Webchat.Api/appsettings.Local.json` (fora do Git) ou variáveis de ambiente (`Passe__Segredo`, `Ias__serp__Credencial`, `ConnectionStrings__Plataforma`).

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
- Tabela ou coluna nova da plataforma que o webchat leia: uma linha em `PermissoesDoWebchatNaPlataforma` no SINC, na mesma entrega, e as cópias em `tests/Webchat.Tests/Plataforma/` atualizadas.

Administração
- Só leitura (RN-AD-07). Toda página exige login, menos `/entrar`; a permissão é conferida na plataforma a cada página.
- Conteúdo de conversa só pelo Razor, que codifica: nada de `Html.Raw`. As páginas não têm JavaScript.
- O log da administração não leva e-mail, senha nem conteúdo de conversa.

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

Implantação
- Configuração nova que produção exige: padrão no `appsettings.json` ou no `appsettings.Production.json`; segredo, uma linha em `deploy/webchat.env.exemplo` e no passo a passo.
- Os arquivos de `deploy/` são modelos: o servidor é a fonte. Mudou um deles: diga no Changelog e no passo a passo que precisa copiar de novo.
- O `bin/deploy` não pode deixar o serviço sem versão no ar: o que pode falhar (compilar, `--preparar`) vem antes da troca da publicação.
- O webchat e o SERPIA escutam só em `127.0.0.1`; a porta de fora é o nginx.

Textos
- Português do Brasil, claro; botões com verbo; erros que dizem o que fazer; sem "com sucesso" e sem exclamação. Siga as diretrizes de comunicação do Sidinho (Especificação RN-IA-06).
- Todo texto que a pessoa vê fica em `Chat:Textos` (Especificação 5.7 e RN-CV-08), nunca no código. A janela só tem cópias de reserva, para quando o estado não chegou.
- O WhatsApp do suporte vem de `Chat:WhatsAppDoSuporte` e só aparece no resumo do último encaminhamento (ADR-011); o texto da IA nunca cita WhatsApp nem telefone.

## Documentação

- Todo commit atualiza `docs/produto/`: item no Changelog em "Não lançado"; linha no Controle de versão se mexer na Especificação; migração ou rota exige a Arquitetura no mesmo commit.
- Decisão técnica nova vira ADR (próximo número); dúvida vira QA.
- Mudança no SINC também atualiza a documentação do SINC.
- Nunca use `--no-verify`.

## _build_plan/

A pasta guarda os prompts dos milestones (`_build_plan/milestones/<N>-<slug>/prompt.md`) e o registro de cada entrega (`milestone-log.md`). É guia, não código: nada no sistema pode depender dela. A fonte oficial é `docs/produto/`.
