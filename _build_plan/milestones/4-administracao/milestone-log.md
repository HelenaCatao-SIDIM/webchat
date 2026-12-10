# M4 — Administração: registro da entrega

Entregue em 10/12/2026, nos repositórios `sinc` (commit `4f9ca63`, mais o registro das decisões do M3 em `fddfcd6`) e `webchat`, branch `claude/eloquent-turing-c59y3q`.

Verificado com o SINC e o webchat rodando juntos na máquina, sobre o banco `plataforma_development` de verdade. Veja "O que não foi verificado".

## O que há de novo no sistema

- A equipe da SIDIM entra no webchat (`/entrar`) com o mesmo e-mail e a mesma senha do SINC.
- Só entra quem tem a permissão "Webchat" (`webchat.conversas`) ou o papel Administrador. Quem não tem vê "Seu usuário não tem acesso ao webchat. Fale com quem gerencia os usuários na SIDIM."
- Usuário inativo e senha errada recebem a mesma resposta: "E-mail ou senha incorretos."
- Retirar a permissão no SINC Admin, desativar o usuário ou trocar a senha dele encerra o acesso na próxima página do webchat.
- Depois de 10 tentativas erradas com o mesmo e-mail em 3 minutos, o login pede para tentar de novo em alguns minutos.
- No SINC Admin, em Papéis, a permissão aparece num grupo novo, "Webchat (Sidinho)". Para todos verem as conversas, basta marcá-la em todos os papéis.
- Na lista "Conversas do Sidinho":
  - as conversas da mais recente para a mais antiga, com protocolo, data, sistema, cliente, pessoa, origem, situação, se precisou de pessoa e as avaliações;
  - os nomes de sistema, cliente e pessoa vêm da plataforma; sem nome cadastrado, aparece o identificador;
  - filtros de período, sistema, cliente, origem, "Só as que precisaram de pessoa" e "Só as com resposta que não ajudou";
  - sem período escolhido, os últimos 30 dias, no horário de Brasília;
  - acima da lista, os indicadores do período: conversas, abertas por erro, respostas que ajudaram, precisaram de pessoa, tempo médio de resposta e custo estimado da IA;
  - 50 conversas por página, com "Mais recentes" e "Mais antigas".
- A busca pelo protocolo aceita como estiver no resumo do WhatsApp (`CH-000123`) ou só o número (`123`, `ch-123`) e abre a conversa.
- No detalhe da conversa:
  - as mensagens em balões, com a hora;
  - em cada resposta do Sidinho, o "Caminho da IA": classificação, confiança, se precisa de pessoa e o motivo, tempo, tokens, custo, revisão do código analisada, passos e evidências;
  - a avaliação da pessoa;
  - perguntas sem resposta, com o motivo da falha;
  - um aviso quando a IA respondeu com um texto que citava WhatsApp ou telefone e ele não foi mostrado à pessoa.
- Ninguém edita nem apaga conversa.
- As telas seguem o tema claro ou escuro do computador.

## O que foi construído

### SINC (commit `4f9ca63`)

| Arquivo | Conteúdo |
|---|---|
| `db/plataforma_migrate/20261210120000_accept_webchat_permissions.rb` | O banco `plataforma` aceita o produto `webchat` em `permissions` (migração aditiva, com volta) |
| `app/services/permissoes_do_webchat_na_plataforma.rb` | O que o usuário de banco do webchat pode fazer na plataforma, no modelo de `PermissoesDoReportsNaPlataforma`: ler 9 tabelas, incluir e alterar só colunas do catálogo em `permissions` |
| `lib/tasks/plataforma.rake`, `bin/deploy` | Tarefa `plataforma:permissoes_webchat`, aplicada a cada publicação do SINC (papel em `WEBCHAT_DATABASE_USER`, padrão `webchat`) |
| `app/models/permission.rb` | Produto "Webchat (Sidinho)" na tela de Papéis |
| `app/models/user.rb` | O webchat entra na lista de serviços do usuário |

Documentação do SINC: ADR-041, Especificação v7.2, Arquitetura e Changelog.

### Webchat

| Arquivo | Conteúdo |
|---|---|
| `Plataforma/PlataformaDbContext.cs` | Contexto do EF só de leitura das tabelas da plataforma; sem migrações; `SaveChanges` lança erro |
| `Plataforma/AcessoDaSidim.cs` | Login (e-mail, bcrypt, ativo, permissão), conferência a cada página e permissões dos papéis, com o Administrador tendo todas |
| `Plataforma/NomesDaPlataforma.cs` | Nomes de sistema, cliente e pessoa (só participantes confirmados) de uma página da lista |
| `Plataforma/CatalogoDePermissoes.cs` | O catálogo `webchat.*` no código e a gravação ao subir (`RegistroDoCatalogo`) |
| `Administracao/ConfiguracaoDaAdministracao.cs` | Cookie, conferência a cada página, política "VerConversas", antiforgery, Data Protection no banco, Razor Pages, cabeçalhos |
| `Administracao/LimiteDeTentativas.cs` | Tentativas erradas de login por e-mail, em memória |
| `Administracao/ConsultaDeConversas.cs` | Lista, filtros, indicadores, protocolo e detalhe |
| `Administracao/CaminhoDaIa.cs` | Lê o resultado guardado da IA (classificação, passos, evidências, métricas), com limites de tamanho |
| `Administracao/Exibicao.cs` | Datas e horas de Brasília, números, dinheiro e os nomes em português de situações, origens e motivos |
| `Administracao/Paginas/` | `Entrar`, `Sair`, `Conversas`, `Conversa` e o layout |
| `wwwroot/admin/admin.css` | Estilo das telas, com as cores da janela, claro e escuro |
| `Dados/Migracoes/20261210114012_Administracao.cs` | Tabela `data_protection_keys` e índice `ix_conversas_aberta_em` |
| `Saude/RotaDeSaude.cs` | `plataforma` na saúde (`ok`, `falha`, `sem_configuracao`) |
| `Configuracao/Opcoes.cs`, `appsettings*.json` | `ConnectionStrings:Plataforma`, `Plataforma:*`, `Administracao:*` |

Rotas: `GET /` (leva a `/conversas`), `GET|POST /entrar`, `POST /sair`, `GET /conversas`, `GET /conversas/{protocolo}`. Detalhes na Arquitetura, "Páginas da administração".

Pacotes novos: `BCrypt.Net-Next` 4.0.3 (confere a senha que o Rails grava) e `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` 8.0.11.

## Decisões tomadas na construção

- **O catálogo é gravado ao subir o serviço**, não por um passo separado do deploy. O ADR-003 diz "a cada publicação", e toda publicação reinicia o serviço. Código novo entra, grupo e descrição são atualizados, código que saiu fica inativo e o de outros produtos não é tocado. Falha ao gravar só vai para o log: a conversa não depende disso. Consequência: desativar `webchat.conversas` direto no banco da plataforma dura até o próximo reinício do webchat. O SINC Admin não oferece isso.
- **O cookie leva um carimbo da senha** (parte do SHA-256 do resumo bcrypt). A cada página o webchat confere o carimbo, e assim trocar a senha no SINC encerra a sessão. O ADR-003 pedia só conferir a permissão a cada requisição; o carimbo fecha também o caso da senha vazada e trocada.
- **Sessão de 12 horas sem uso**, renovada a cada página, como a sessão do painel do SINC.
- **Limite de login por e-mail, só com as tentativas erradas**: 10 em 3 minutos, o mesmo número do SINC. É por e-mail e não por IP porque, atrás do nginx, todos chegam do mesmo endereço. Entrar certo zera a conta. A memória nunca é apagada de uma vez: só os e-mails sem falha recente são esquecidos. Isso evita que alguém zere a conta de um e-mail errando com milhares de outros (teste próprio).
- **E-mail desconhecido também passa pelo bcrypt** (com um resumo falso), para o tempo de resposta não revelar quem existe.
- **Chaves do Data Protection no banco do webchat** (`data_protection_keys`), para o cookie valer depois de reiniciar. Ficam sem cifra, como o ASP.NET avisa no log ao subir ("No XML encryptor configured"). Quem lê o banco do webchat já lê as conversas, e o cookie só dá acesso a elas, que também ficam no banco.
- **Redirecionamentos com só o caminho**, sem esquema e host. O ASP.NET monta o endereço do login com o host da requisição; atrás do nginx, ele seria o do proxy (`127.0.0.1:3200`). Assim o webchat não precisa de `ForwardedHeaders` nem de `proxy_set_header Host` no nginx.
- **Cookie `Secure` sempre fora de desenvolvimento e testes**, mesmo que a requisição chegue em `http` do nginx.
- **Período padrão de 30 dias**, contados em dias inteiros de Brasília. Sem ele, a lista e os indicadores do piloto somariam tudo desde o começo.
- **Tempo médio de resposta = quanto a IA levou** em cada pergunta, medido pelo webchat na chamada (`duracao_ms`). Não inclui a espera na fila, que no piloto é quase zero.
- **Custo = soma de `metricas.custoEstimadoUsd`** do resultado guardado. Resposta sem o número não soma.
- **"Respostas que ajudaram"** conta respostas e encaminhamentos com texto da IA avaliados, como a janela oferece o "Isso ajudou?".
- **Nomes dos motivos do SERPIA em português, no código** (`Exibicao.MotivoDoEncaminhamento`), como "Pediu atendimento" e "Baixa confiança". São textos da equipe, não da pessoa do ERP, e por isso não ficaram em `Chat:Textos`. Motivo novo aparece com o identificador até ganhar nome.
- **A plataforma é opcional em desenvolvimento.** Sem `ConnectionStrings:Plataforma`, a janela funciona e a administração diz que a plataforma não está ligada. Em produção, o serviço não sobe sem ela.
- **Testes com uma plataforma de verdade.** Cada rodada cria um banco `plataforma_test_<id>` com a estrutura de `tests/Webchat.Tests/Plataforma/estrutura.sql` (gerada com `pg_dump` do SINC). O webchat entra nele com um papel que tem só as permissões de `permissoes-do-webchat.sql`, a cópia do que o SINC aplica. Isso prova que o webchat não precisa de mais nada. Exige CREATEROLE no usuário `webchat` do PostgreSQL local.

## Diferenças em relação à documentação

- Nenhuma regra mudou. A Especificação v1.4 registra os esclarecimentos acima (RN-AD-01, RN-AD-03, RN-AD-04 e RN-AD-05).
- O ADR-003 fala em "gravado na plataforma a cada publicação". O catálogo é gravado ao subir o serviço, o que inclui cada publicação (decisão acima).
- A conferência da estrutura da plataforma no deploy do webchat (ADR-003) não foi feita: o `bin/deploy` do webchat é do M6.

## Testes

- `dotnet test`: 141 testes, 0 falhas. `node --test tests/janela/*.test.mjs`: 7, 0 falhas.
- Novos:
  - `AdministracaoTests.cs` (15):
    - entra com a permissão, com a senha gravada pelo Rails do SINC;
    - recusa sem permissão; inativo e senha errada com a mesma resposta;
    - permissão revogada, permissão desativada no catálogo, usuário desativado e senha trocada valem na próxima página;
    - o Administrador entra sem linha em `role_permissions`;
    - volta à página pedida depois do login, sem aceitar endereço de fora;
    - "Sair"; formulário sem antiforgery; limite de tentativas;
    - cabeçalhos; produção sem a plataforma; desenvolvimento sem a plataforma.
  - `PlataformaTests.cs` (4):
    - o usuário de banco do webchat não grava em `users`, não lê `sessions` e não grava em outras tabelas;
    - o catálogo é gravado ao subir sem tocar no de outros produtos e não muda nada da segunda vez;
    - o contexto da plataforma não tem migrações e não grava;
    - a saúde mostra a plataforma.
  - `ListaDeConversasTests.cs` (8, com 9 casos de filtro), com cinco conversas de teste:
    - lista com os nomes da plataforma;
    - indicadores do período e de todo o tempo;
    - filtros;
    - dias de Brasília;
    - protocolo do resumo, como está e digitado;
    - detalhe com o caminho da IA;
    - texto da conversa com HTML aparece como texto e não vai para o log;
    - páginas mantendo os filtros.
  - `LimiteDeTentativasTests.cs` (2): falhas com milhares de outros e-mails não zeram a conta de um e-mail; a conta vence depois da janela e entrar certo zera.
- No SINC: 38 testes dos arquivos mexidos, 0 falhas, e rubocop sem ofensas.
- Ponta a ponta, com Playwright:
  - SINC em desenvolvimento (porta 3000) e webchat (porta 5090) sobre `plataforma_development`;
  - um papel "Suporte do Sidinho" com `webchat.conversas` e um usuário com esse papel, criados no SINC de desenvolvimento;
  - o login no webchat com esse usuário (e-mail com maiúsculas) mostrou as 16 conversas de desenvolvimento e os indicadores;
  - a busca `ch-16` abriu `CH-000016` com o caminho da IA;
  - o filtro "precisaram de pessoa" trouxe 13;
  - no SINC Admin, o grupo "Webchat (Sidinho)" apareceu em Papéis; desmarcar `webchat.conversas` e salvar fez a próxima página do webchat ir para o login com "Seu usuário não tem mais acesso ao webchat";
  - marcar de novo devolveu o acesso; telas conferidas no claro e no escuro.

## O que não foi verificado

- A administração atrás do nginx, com https e o certificado de verdade (M6).
- Com conversas de clientes de verdade: em desenvolvimento, os tenants não têm cliente ligado na plataforma (`sem_cliente`), e a lista mostra o identificador (`42`), como manda a RN-AD-06. Os nomes de cliente e pessoa foram verificados nos testes, com a plataforma de teste.
- O desempenho da lista com muitas conversas. Há índice por data de abertura e a lista pede uma página por vez, mas não houve teste de carga.

## Para o próximo milestone

M6:
- Configurar `ConnectionStrings__Plataforma` no ambiente do `webchat-web`, com o usuário de banco `webchat` criado à mão na plataforma (comando na Arquitetura do SINC, ADR-041). Sem ela, o serviço não sobe em produção.
- O `bin/deploy` do SINC já aplica `plataforma:permissoes_webchat`. Publique o SINC antes do webchat.
- O `bin/deploy` do webchat precisa conferir as tabelas e colunas da plataforma que o webchat lê, e parar se faltar alguma (ADR-003). A lista está em `PermissoesDoWebchatNaPlataforma`, no SINC.
- Depois de publicar, dar `webchat.conversas` aos papéis da equipe no SINC Admin. O Administrador já entra.
- O log do primeiro início avisa que as chaves do Data Protection ficam sem cifra. É esperado (decisão acima).

M5: nada muda na administração. A conversa aberta pelo erro já aparece com a origem "Erro na tela" e conta em "Abertas por erro".

## Para a documentação

- **ADR (sugestão), sessão da administração:**
  - carimbo da senha no cookie, conferido a cada página;
  - 12 horas sem uso;
  - chaves do Data Protection no banco do webchat, sem cifra;
  - redirecionamentos só com o caminho;
  - limite de login por e-mail que nunca apaga tudo.

  Pode ser uma nota no ADR-003 ou um ADR novo.
- **ADR (sugestão), testes contra a plataforma:** banco de teste a partir de uma cópia da estrutura do SINC e papel com só as permissões que o SINC concede. Mudança na plataforma ou em `PermissoesDoWebchatNaPlataforma` exige atualizar as cópias em `tests/Webchat.Tests/Plataforma/`.
- **Registrado nesta mesma entrega:**
  - Especificação v1.4;
  - QA-008, a lacuna do M2 sobre avisar a equipe quando a IA recusa a credencial. Continua aberta: o detalhe mostra o motivo, mas não há alerta.
- **Textos das telas da administração** (login, recusas, rótulos, nomes dos motivos) foram escritos na construção e estão no código. São para a equipe da SIDIM, não para a pessoa do ERP. Ficam para a revisão da Helena, se ela quiser.
