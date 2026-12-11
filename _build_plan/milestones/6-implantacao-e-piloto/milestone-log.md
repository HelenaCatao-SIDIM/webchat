# M6 — Implantação e piloto: registro

Em construção. Em 10/12/2026 ficou pronta e ensaiada a implantação, nos repositórios `webchat` e `serpia` (e a documentação do `sinc`), branch `claude/eloquent-turing-c59y3q`. Falta rodar o passo a passo no servidor do SINC e ligar o piloto: isso é da Helena ou da equipe ("Você prepara, eu rodo"). Só depois o M6 fica entregue.

O M5 (abre no erro) não foi construído, porque espera a QA-002. A Helena pediu para seguir com o M6 assim mesmo: o piloto começa sem a abertura no erro, só com a bolinha.

## O que há de novo no sistema

- Ainda nada para quem usa: o Sidinho segue só em desenvolvimento até a implantação ser feita no servidor.
- Está pronto o passo a passo para instalar o Sidinho no servidor do SINC (`deploy/README.md` do webchat):
  - o webchat em `https://webchat.sidim.com.br`;
  - o SERPIA na mesma máquina, atendendo só o webchat.
- Publicar uma versão nova é um comando, `bin/deploy`. Se algo estiver faltando (um segredo, uma permissão na plataforma), ele diz o quê e o Sidinho continua no ar com a versão anterior.
- `bin/voltar` volta para a versão anterior.
- Em produção não existe o painel da equipe do SERPIA (a tela de testar perguntas). Os testes continuam no SERPIA da máquina de cada um.
- O código do SERP que o SERPIA lê é atualizado todo dia, de madrugada.
- O piloto começa sem a abertura no erro (M5).

## O que foi construído

### Webchat

- `src/Webchat.Api/Implantacao/PreparacaoDaPublicacao.cs`: o comando `--preparar`, que o `bin/deploy` roda com a publicação nova antes de ela entrar no ar. Ele faz, nesta ordem:
  1. confere a configuração (a mesma conferência de quando o serviço sobe);
  2. confere a plataforma: as tabelas e colunas que o contexto da plataforma lê, tiradas do próprio modelo do EF; a inclusão e a alteração das colunas do catálogo em `permissions`; o uso da sequência `permissions_id_seq`;
  3. aplica as migrações do banco do webchat;
  4. grava o catálogo `webchat.*`.

  Termina com 0, ou com 1 e o motivo, por exemplo "Faltam na plataforma, ou o usuário de banco do webchat não pode ler: client_users.nome, … Confira se o SINC foi publicado antes".
- `Program.cs`: com `--preparar`, roda a preparação e sai sem subir o serviço. Antes de sair, fecha o app: sem isso, o log do console (que sai por outra thread) se perdia e a falha saía sem motivo.
- `appsettings.Production.json`: a IA do SERP de produção (`Simulada` falso, SERP, `http://127.0.0.1:3300/api/chat`, 200 segundos).
- `deploy/`:
  - `webchat-web.service`;
  - `nginx/webchat.sidim.com.br.conf`;
  - `sudoers/webchat-deploy`;
  - `webchat.env.exemplo`;
  - `README.md`: o passo a passo da primeira implantação, do webchat e do SERPIA, e de cada publicação.
- `bin/deploy` e `bin/voltar` (descritos na Arquitetura, "Implantação e ambientes").
- `.gitignore`: `publicado/` e `publicado.*/`.
- Testes (`tests/Webchat.Tests/ImplantacaoTests.cs`, 6):
  - num banco novo, a preparação migra e grava o catálogo, e na segunda vez não aplica nada;
  - em produção bastam os segredos (a IA do SERP vem do `appsettings.Production.json`);
  - a plataforma completa passa;
  - sem poder ler uma tabela, a preparação para e diz quais colunas faltam;
  - sem poder alterar o catálogo, ela para e diz isso;
  - com a plataforma fora do ar, ela para sem mostrar a senha.
- `Infra/FabricaDoWebchat.cs`: um ajuste com valor nulo tira o padrão dos testes, para valer o do `appsettings.Production.json`.

### SERPIA

- `Painel:Habilitado` (padrão `true`). Falso: só `GET /api/saude` e `POST /api/chat` respondem. A página, os arquivos estáticos, `/api/projeto*` e `/api/conversas*` respondem 404. O log de início diz "Painel: ligado/desligado". Dois testes novos; 267 passam.
- `deploy/`:
  - `serpia-web.service` (`127.0.0.1:3300`, painel e gravação de conversas desligados, código do SERP em `/var/lib/serpia/projeto`);
  - `serpia-projeto.service` e `serpia-projeto.timer` (todo dia às 06:00 UTC, com o `scripts/sync-projeto.sh`);
  - `sudoers/serpia-deploy`;
  - `serpia.env.exemplo`.
- `bin/deploy`: pull da `master` (a branch principal do SERPIA), compilação numa pasta nova, troca, reinício, saúde. Depois confere duas coisas:
  - que o SERPIA escuta só em `127.0.0.1`;
  - que o painel está fechado (`/api/conversas` responde 404) e o chat exige a credencial (401 sem ela).

  `bin/voltar` volta a publicação anterior.
- `.gitignore`: o `bin/` da raiz (os scripts) deixou de ser ignorado; `.env.local` e `publicado*` são ignorados.

### SINC

Nenhum código. O `bin/deploy` do SINC já aplica as permissões do webchat (M4), e o backup noturno já faz o `pg_dump` de todo banco. Só a documentação ganhou o webchat e o SERPIA neste servidor e a ordem de publicação.

## Ensaio

Feito numa máquina Linux (o contêiner deste trabalho), seguindo o passo a passo, com:
- os usuários `webchat` e `serpia`;
- repositórios Git locais no lugar do GitHub e do Azure DevOps (um "SERP" de mentira);
- o PostgreSQL local com um usuário de banco de ensaio, `webchat_ensaio`, que recebeu as permissões pelo `plataforma:permissoes_webchat` do SINC sobre o `plataforma_development`;
- o nginx com o site do webchat.

A máquina não tem systemd rodando: um `systemctl` de ensaio subia os serviços lendo os mesmos `.service`, como o usuário e com o ambiente deles.

Resultados:
- `systemd-analyze verify` das quatro unidades e `visudo -c` sem erro.
- Primeiro deploy do webchat:
  - configuração conferida;
  - plataforma conferida;
  - 2 migrações aplicadas;
  - catálogo gravado (1 permissão);
  - troca da publicação e reinício pelo sudoers;
  - saúde `{"status":"ok","banco":"ok","plataforma":"ok","chatAtivo":true,"ias":[{"sistema":"serp","configurada":true,"simulada":false}]}`.

  No segundo deploy: "0 migrações aplicadas".
- Pelo nginx (`Host: webchat.sidim.com.br`):
  - a saúde responde;
  - a janela pode abrir em quadro de `https:`, com HSTS;
  - `/conversas` leva ao login, com `X-Frame-Options: DENY`;
  - um corpo de 100 KB é recusado (413);
  - outro `Host` responde 404.
- `serpia-projeto` clonou o "SERP". O deploy do SERPIA conferiu:
  - a saúde, com a revisão do código;
  - que escuta só em `127.0.0.1:3300`;
  - painel 404 e chat sem credencial 401.
- Uma conversa de ponta a ponta pelo nginx, com um passe assinado com o segredo do ensaio: a pergunta foi aceita, o trabalhador chamou o SERPIA com a credencial e o SERPIA respondeu pelo modelo (7 iterações, cerca de 33 mil tokens de entrada). A chave usada foi a que estava versionada no `appsettings.json` do SERPIA, não a falsa do `.env.local` do ensaio: ver a decisão 13. Como o "SERP" de mentira não tem a tela, a resposta foi "informação insuficiente", e o webchat mostrou o encaminhamento com o resumo. Eventos:
  - `aberta`;
  - `pergunta_enviada`;
  - `ia_respondeu` (11,8 s);
  - `precisa_de_pessoa` com o motivo `baixa_confianca`.
- Falhas provocadas:
  - com o segredo do passe curto, o deploy parou no `--preparar` ("Configuração inválida: Passe:Segredo precisa de pelo menos 32 bytes…") e a versão no ar não mudou;
  - com a plataforma fora do ar, parou com "A preparação falhou: NpgsqlException: Failed to connect…", sem a senha;
  - com o SERPIA em `0.0.0.0`, o deploy dele parou ("O SERPIA está escutando fora de 127.0.0.1").
- `bin/voltar` voltou a publicação anterior, com a saúde `ok` depois.
- Testes: webchat 147 (.NET) e 7 (janela); SERPIA 267.

Tudo do ensaio foi apagado depois: usuários, pastas, unidades, sudoers, site do nginx, banco e usuário de banco.

## Decisões tomadas que a documentação não previa

1. O SERPIA em `127.0.0.1:3300`, usuário `serpia`, painel desligado, código do SERP atualizado por timer (ADR-012, QA-001 decidida pela Helena).
2. O endereço vai em `Urls` no `.service`, não em `ASPNETCORE_URLS`. O `appsettings.json` do SERPIA tem `"Urls": "http://+:8080"`, que passa por cima de `ASPNETCORE_URLS`: no ensaio, o SERPIA escutou em `0.0.0.0:8080`. Uma variável `Urls` vale mais que o appsettings. O webchat faz igual, e os dois `bin/deploy` conferem que o serviço escuta só em `127.0.0.1`.
3. `--preparar` antes da troca, numa pasta nova. O ADR-010 diz que a publicação faz pull, publish, migrações e reinício. A ordem ficou: compila em `publicado.novo/`, confere e migra com a versão nova, só então troca e reinicia. Uma falha de compilação ou de configuração não tira o Sidinho do ar. A versão anterior fica para o `bin/voltar`.
4. A conferência da plataforma vem do modelo do EF (as colunas que o webchat lê), mais as permissões de gravação do catálogo coluna por coluna. O `information_schema` mostra a coluna para quem tem qualquer permissão na tabela: sem o UPDATE, a falta só aparecia ao gravar.
5. Em produção as migrações não rodam ao subir (`Banco:MigrarAoIniciar` falso, como já era): quem migra é o `bin/deploy`.
6. `appsettings.Production.json` com o que não é segredo da IA de produção. O `.env.local` fica só com os segredos.
7. Valores do `.env.local` entre aspas simples: o systemd (`EnvironmentFile`) e o bash (o `bin/deploy` lê o mesmo arquivo para o `--preparar`) entendem do mesmo jeito.
8. `dotnet publish --disable-build-servers`: no ensaio, cada deploy deixava compiladores rodando uns 10 minutos, ocupando memória no servidor do SINC.
9. O código entra com `git init` mais `fetch`, não com `git clone`: a pasta do usuário já tem o `.ssh` da chave de deploy, e o `git clone` recusa pasta que não está vazia.
10. O timer do SERP roda às 06:00 UTC (03:00 em Brasília), depois do backup das 03:00 UTC, e o `serpia-projeto.service` chama o script com `bash`, porque o `sync-projeto.sh` não está marcado como executável no Git.
11. O nginx não põe `X-Frame-Options` (a janela abre em quadro; a administração já manda `DENY`) e limita o corpo a 64 KB (a mensagem tem até 1.000 caracteres).
12. Acesso ao Azure DevOps por token pessoal só de leitura (decidido pela Helena em 10/12/2026, nota no ADR-012). O token fica no `~/.git-credentials` do `serpia` (`credential.helper store`), não na URL:
    - na URL, ele ia para o log do `serpia-projeto` (o script escreve "Clonando <url>"), para a lista de processos e para o `.git/config` da cópia;
    - a URL não pode ter o `<organização>@` que o botão Clone do Azure põe: com usuário na URL, o git só aceita credencial desse usuário (testado com `git credential fill`);
    - o `sync-projeto.sh` passou a esconder usuário e token no log, se alguém os puser na URL.
13. A chave da OpenAI estava versionada no `appsettings.json` do SERPIA (commit de 09/12/2026, repositório privado) e passava por cima da do servidor: o `Program.cs` lê o `Agente:ApiKey` antes do `OPENAI_API_KEY`. Em produção, a chave do `.env.local` seria ignorada. Correção:
    - a chave saiu do `appsettings.json`;
    - o `.env.local` do SERPIA usa `Agente__ApiKey`, que vale mesmo que um appsettings tenha outra;
    - o teste `ConfiguracaoTests` falha se uma chave voltar a um appsettings versionado.

    A chave antiga continua no histórico do Git e passou por este ambiente de trabalho: precisa ser revogada no painel da OpenAI, e o servidor usa uma nova.
14. Primeiro teste em produção (10/12/2026, Helena). "Não tô conseguindo fazer a emissão de nota" voltou direto como encaminhamento ("Não tenho informações suficientes…"), sem nenhum passo de investigação. A Helena: falta de informação não é o mesmo que estar fora do alcance; o Sidinho tem que navegar no código e perguntar o que falta, com o que o SERP tem, antes de encaminhar. Duas causas no SERPIA:
    - nada obrigava o modelo a usar as ferramentas antes de responder;
    - toda resposta sem confiança alta virava o texto de encaminhamento, inclusive uma pergunta ao usuário.

    Correção no SERPIA (`8b74b9c`), sem mudança no webchat:
    - a primeira rodada exige ao menos uma ferramenta, salvo mensagem só de cortesia;
    - relato sem detalhe é investigado (a tela, as validações e as mensagens do fluxo) e volta com uma pergunta que cita as opções reais da tela, como a etapa em que para, a mensagem exata, ou se a dúvida é como fazer;
    - a pergunta chega como resposta com texto, sem "precisa de pessoa" (campo novo `perguntaAoUsuario`, que o webchat ignora);
    - depois de duas perguntas seguidas sem resolver, encaminha (`Agente:Escopo:PerguntasSeguidas`);
    - o encaminhamento fica para o que está fora do alcance: etapa do suporte, correção de dado, defeito confirmado, pedido de pessoa.

    Não foi testado com o modelo de verdade nem com o código do SERP: só com o modelo roteirizado dos testes. A conferência é repetir a pergunta no piloto depois de publicar o SERPIA.
15. Segundo teste (10/12/2026, depois do merge de HelenaCatao-SIDIM/serpia#2). A mesma pergunta voltou com uma validação de nota de produto (NCM e origem do ICMS), sem o Sidinho saber se a nota era de produto ou de serviço. A Helena: o primeiro passo é montar o contexto completo da situação (o que a pessoa está fazendo, que tipo de nota, em que momento dá erro, o que está preenchendo) e só depois procurar no código.

    Correção no SERPIA (`36b57ac`), sem mudança no webchat:
    - no primeiro relato vago (curto, sem a mensagem de erro), o Sidinho só consulta o sistema para saber as opções (tipos de nota, etapas) e responde só com perguntas, uma por linha;
    - se a resposta do modelo trouxer causa, validação ou detalhe interno, vale um pedido fixo (`Suporte:MensagemPedirContexto`);
    - esse pedido nunca é encaminhado;
    - com a resposta da pessoa, ele investiga a causa, e uma regra do código só vale como causa se o contexto mostrar que ela se aplica.

    Ficou para depois: mandar um print na conversa, que precisa de anexo no webchat (a Helena sugeriu para um segundo momento).

    Entrou na `master` junto com HelenaCatao-SIDIM/serpia#3, de outra sessão. O #3 mediu em produção que a regra de perguntar e a ferramenta obrigatória em toda pergunta pioravam as perguntas bem feitas. Antes, 2 de 2 respostas confirmadas; com a regra, 0 de 5. Por isso ele deixou as duas só para o relato vago e para a resposta a uma pergunta do agente. Ele também passou a responder saudação e agradecimento sem o modelo. Na junção (HelenaCatao-SIDIM/serpia#4, merge `b5ade32`), o desenho do #3 ficou inteiro: o pedido de contexto entrou porque vale só no primeiro relato vago, e o que ia para o prompt geral saiu.

16. Terceiro teste (11/12/2026). A resposta veio como "Encontrei o caminho de emissão da nota a partir de Pedidos, na tela de Pedidos, no painel Nota fiscal, pela ação Criar nota. O sistema valida o pedido…". A Helena: o Sidinho tem que ser afirmativo, seguro da resposta, "A emissão da nota pode ser feita pela tela de Pedidos…", e não "encontrei". A causa estava no próprio prompt do SERPIA: as diretrizes de comunicação davam "encontrei" como exemplo de primeira pessoa.

    Correção no SERPIA (`4ec4f7d`, branch `claude/eloquent-turing-c59y3q`), sem mudança no webchat:
    - as diretrizes pedem que ele afirme o que o sistema faz, no presente, começando pela resposta, sem narrar a busca (encontrei, localizei, verifiquei, pelo que vi). Ele também não abre com o que não conseguiu concluir. A primeira pessoa fica para quando ele fala de si;
    - a segurança vale para o que o sistema faz. Uma causa sem evidência continua dita como possibilidade (RN-IA-06, "não inventa informação");
    - se a resposta ainda narrar a busca, o SERPIA a reescreve uma vez. Se a reescrita não servir, fica o texto original, sem encaminhar. A forma negada ("não encontrei o filtro") fica de fora: é como a limitação é dita.

    RN-IA-06 complementada na Especificação v1.5. A `master` do SERPIA já tinha HelenaCatao-SIDIM/serpia#5, de outra sessão: na segunda rodada, o Sidinho não pergunta de novo o que a pessoa respondeu.

## O que não foi verificado

- O servidor de verdade: systemd (no ensaio, um imitador), o certificado e o HTTPS (o cookie da administração é `Secure`, então o login só funciona com o certificado), o IPv6 (o contêiner não tem; o site do nginx escuta nos dois).
- As chaves de deploy no GitHub, o acesso ao Azure DevOps e o acesso do servidor ao `api.nuget.org` e ao `api.openai.com`.
- O código do SERP de verdade: o tempo da primeira indexação e a memória do SERPIA com ele, no mesmo servidor do SINC, do ReportS e do PostgreSQL.
- O SINC de produção com `WEBCHAT_URL` e `WEBCHAT_PASSE_SECRET`, e a bolinha no SERP de um cliente. Se as páginas do SERP não forem `https`, a janela não abre no quadro (`frame-ancestors https:`, ADR-005).
- O backup da noite com o `webchat_production`.
- A administração atrás do nginx com login de verdade (no ensaio, só o redirecionamento para o login).

## O que falta para fechar o M6

1. Feito em 10/12/2026: a branch foi levada para a que cada `bin/deploy` publica.
   - `sinc`: juntada à `main` (HelenaCatao-SIDIM/sinc#19, merge `d6877be`);
   - `serpia`: juntada à `master`, a branch principal dele (HelenaCatao-SIDIM/serpia#1, merge `870062c`). O `bin/deploy` do SERPIA publica a `master`;
   - `webchat`: `main` criada a partir desta branch. Falta deixá-la como padrão no GitHub (Settings > General > Default branch): o proxy deste ambiente não muda configuração de repositório.
2. Decidir (o acesso ao Azure DevOps já foi decidido: token só de leitura, decisão 12):
   - o ramo do SERP que o SERPIA lê (`SERP_BRANCH`: o que está com os clientes);
   - os preços do modelo para o custo estimado (`Agente__Preco__*`; com zero, o custo aparece zerado na administração);
   - o cliente do piloto.
3. Revogar a chave da OpenAI que estava no `appsettings.json` do SERPIA e criar uma nova só para o servidor (decisão 13). Na `master` do SERPIA já estão a chave fora do appsettings e as perguntas antes do encaminhamento (HelenaCatao-SIDIM/serpia#2, decisão 14), a cortesia sem modelo (#3) e o pedido de contexto (#4, decisão 15). O tom afirmativo (decisão 16) está na branch `claude/eloquent-turing-c59y3q` do SERPIA, ainda fora da `master`. Falta levá-lo à `master`, publicar o SERPIA de novo (`sudo -iu serpia /var/www/serpia/bin/deploy`) e repetir no piloto a pergunta da emissão de nota.
4. Rodar `deploy/README.md` no servidor, na ordem: SINC, SERPIA, webchat.
5. Conferir o "Pronto quando" (passo 10 do passo a passo) e anotar a memória do servidor com o SERPIA.

## O que o próximo milestone precisa saber

- M5: quando a QA-002 sair, a entrega é no SINC (o `sinc.js`) e no webchat (origem `erro_na_tela`). Não muda nada na implantação: publique o SINC e depois o webchat.
- Toda tabela ou coluna nova da plataforma que o webchat leia entra sozinha na conferência do `--preparar`, porque ela vem do modelo do EF. O SINC precisa estar publicado antes, com a permissão em `PermissoesDoWebchatNaPlataforma`; sem isso, o deploy do webchat para e diz o que falta.
- Configuração nova obrigatória em produção: padrão no `appsettings.Production.json` ou linha no `deploy/webchat.env.exemplo` e no passo a passo (AGENTS.md, "Implantação").

## Diferenças em relação à documentação

- O M6 dependia do M5 e foi feito antes, a pedido da Helena.
- O ADR-010 diz "git pull, dotnet publish, migrações, reinício". Ficou nessa ordem, mas com a conferência e a migração feitas pela versão nova antes da troca, e com a versão anterior guardada (decisão 3).
- O SINC não precisou de código no M6: o `bin/deploy` dele já aplicava as permissões do webchat (M4), e o backup já cobria todo banco.
- A QA-001 falava da memória do SERPIA com o código do SERP carregado. Ela não foi medida: o ensaio usou um "SERP" de mentira.

## Para a documentação

- ADR-012 registrado (QA-001 decidida): revisar na próxima rodada da skill.
- ADR-010: cabe uma nota datada sobre como ficou o `bin/deploy` (publicação numa pasta nova, `--preparar` antes da troca, `bin/voltar`), sem mudar a decisão.
- QA nova, a abrir: acompanhamento da memória do servidor do SINC com o SERPIA, e o que fazer se faltar (limite no serviço, outro servidor pelo ADR-012, alternativa A).
- QA-008 (aviso de credencial recusada) fica mais importante no piloto: uma credencial trocada de um lado só derruba o Sidinho do SERP, e hoje só se vê no detalhe da conversa ou no log.
- Especificação: sem linha nova no Controle de versão. A pergunta do Sidinho (decisão 14) é uma resposta com texto da IA, então cabe no RN-IA-03 e no RN-CV-06 como estão.
- Anexo de imagem (print) na conversa: pedido da Helena para um segundo momento. Muda a janela, o contrato com a IA (ADR-007) e a guarda das mensagens; precisa de QA antes de entrar.
- RN-CV-07, a decidir: a pergunta do Sidinho também recebe "Isso ajudou?", porque tem texto da IA. Se ela deve ficar sem avaliação, como as mensagens fixas, o webchat pode ler o `perguntaAoUsuario` que o SERPIA já manda. Isso muda o RN-CV-07 e pede uma nota datada no ADR-007.
