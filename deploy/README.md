# Implantação no servidor do SINC

Passo a passo da primeira implantação do Sidinho em produção: o webchat (ADR-010) e o SERPIA (ADR-012), no servidor do SINC, ao lado do SINC e do ReportS. Depois da primeira vez, cada publicação é só o `bin/deploy` (ver "Cada publicação").

Ensaiado em 10/12/2026 numa máquina Linux sem systemd: os `bin/deploy`, os modelos e o nginx deste passo a passo funcionaram. Não foram ensaiados o certificado, o acesso ao GitHub e ao Azure DevOps e o código do SERP de verdade (ver o milestone-log do M6).

## O que fica onde

| O quê | Onde |
|---|---|
| Webchat | usuário `webchat`; código em `/var/www/webchat`; segredos em `/var/www/webchat/.env.local` (modo 600); serviço `webchat-web` em `127.0.0.1:3200`; nginx em `webchat.sidim.com.br`; banco `webchat_production` |
| SERPIA | usuário `serpia`; código em `/var/www/serpia`; segredos em `/var/www/serpia/.env.local` (modo 600); serviço `serpia-web` em `127.0.0.1:3300`, sem nginx; código do SERP em `/var/lib/serpia/projeto`, atualizado pelo `serpia-projeto.timer` |
| Publicação | `publicado/` (no ar), `publicado.anterior/` (a de antes, para o `bin/voltar`) e `publicado.novo/` (enquanto compila), dentro da pasta de cada um |
| Modelos | `deploy/` deste repositório (webchat) e `deploy/` do SERPIA |

## Antes de começar

- As branches do M3, M4 e M6 juntadas à branch principal de cada repositório, que é a que o `bin/deploy` publica: `main` no `sinc` e no `webchat`, `master` no `serpia`.
- DNS: `webchat.sidim.com.br` apontando para o servidor do SINC.
- Saída do servidor para: `github.com` (código), `api.nuget.org` (a compilação baixa os pacotes), `api.openai.com` (o modelo) e o Azure DevOps (o código do SERP).
- Dois segredos novos, gerados uma vez (`openssl rand -hex 32`):
  - o **segredo do passe**: vai no `.env.local` do webchat (`Passe__Segredo`) e no SINC (`WEBCHAT_PASSE_SECRET`);
  - a **credencial do webchat**: vai no `.env.local` do webchat (`Ias__serp__Credencial`) e no do SERPIA (`Webchat__Credencial`).
- A chave da OpenAI do SERPIA.
- Um token pessoal do Azure DevOps só de leitura, para o SERPIA ler o código do SERP. No Azure DevOps, em User settings > Personal access tokens, confira:
  - a organização é a do SERP;
  - o escopo é só Code: Read;
  - a data de validade está anotada: quando vencer, o código do SERP para de atualizar.

  O valor do token só aparece quando ele é criado: sem ele guardado, gere outro.

Os comandos abaixo rodam como um usuário com `sudo`, numa cópia destes arquivos (por exemplo, depois do passo 3, em `/var/www/webchat/deploy` e `/var/www/serpia/deploy`).

## 1. Pacotes

```bash
sudo apt-get install -y dotnet-sdk-8.0 nginx certbot python3-certbot-nginx
```

O nginx e o certbot já servem o SINC e o ReportS. Os serviços chamam `/usr/bin/dotnet`: se `which dotnet` mostrar outro caminho, ajuste o `ExecStart` dos dois `.service`.

## 2. Usuários

```bash
sudo adduser --system --group --home /var/www/webchat --shell /bin/bash webchat
```

```bash
sudo adduser --system --group --home /var/www/serpia --shell /bin/bash serpia
```

```bash
sudo install -d -o serpia -g serpia -m 750 /var/lib/serpia /var/lib/serpia/dados
```

## 3. Código (chave de deploy só de leitura)

Para cada um (`webchat` e `serpia`), crie a chave do usuário:

```bash
sudo -u webchat install -d -m 700 /var/www/webchat/.ssh
```

```bash
sudo -u webchat ssh-keygen -t ed25519 -N '' -C 'webchat@servidor-do-sinc' -f /var/www/webchat/.ssh/id_ed25519
```

Cadastre o `/var/www/webchat/.ssh/id_ed25519.pub` no GitHub, no repositório `webchat`, em Settings > Deploy keys, sem "Allow write access". Depois confira a impressão digital do GitHub e aceite:

```bash
sudo -iu webchat ssh -T git@github.com
```

A pasta já tem o `.ssh`, então o código entra com `git init` em vez de `git clone`:

```bash
sudo -iu webchat bash -c 'cd /var/www/webchat && git init -q -b main && git remote add origin git@github.com:HelenaCatao-SIDIM/webchat.git && git fetch -q origin main && git checkout -q -f -B main origin/main'
```

Repita para o SERPIA, com `serpia`, `/var/www/serpia`, `git@github.com:HelenaCatao-SIDIM/serpia.git` e a branch `master` no lugar de `main`:

```bash
sudo -iu serpia bash -c 'cd /var/www/serpia && git init -q -b master && git remote add origin git@github.com:HelenaCatao-SIDIM/serpia.git && git fetch -q origin master && git checkout -q -f -B master origin/master'
```

## 4. Bancos

O usuário de banco `webchat` é o mesmo da administração (ADR-003). A senha vai nas duas conexões do `.env.local` do webchat:

```bash
sudo -u postgres createuser --login --pwprompt webchat
```

```bash
sudo -u postgres createdb -O webchat webchat_production
```

Depois, publique o SINC como sempre (`bin/deploy` do SINC): ele aplica as permissões do usuário `webchat` no banco `plataforma` (`plataforma:permissoes_webchat`, SINC ADR-041). Enquanto o usuário não existia, esse passo não fazia nada. O backup noturno (`/usr/local/bin/sinc-backup.sh`) já faz o `pg_dump` de todo banco, então o `webchat_production` entra sozinho.

## 5. Segredos

```bash
sudo -u webchat install -m 600 /var/www/webchat/deploy/webchat.env.exemplo /var/www/webchat/.env.local
```

```bash
sudo -u serpia install -m 600 /var/www/serpia/deploy/serpia.env.exemplo /var/www/serpia/.env.local
```

Troque cada `TROQUE` (por exemplo, com `sudo -u webchat nano /var/www/webchat/.env.local`). Valores entre aspas simples, sem aspas simples dentro.

- Webchat: as duas conexões com a senha do passo 4, o segredo do passe e a credencial do webchat.
- SERPIA:
  - a chave da OpenAI e a mesma credencial do webchat;
  - os preços do modelo (por milhão de tokens, da tabela do provedor; com zero, o custo aparece zerado na administração);
  - o ramo do SERP (`SERP_BRANCH`);
  - o repositório (`SERP_REPOSITORIO`), com a URL `https` **sem usuário nem token**: `https://dev.azure.com/<organização>/<projeto>/_git/<repositório>`. O botão Clone do Azure mostra `https://<organização>@dev.azure.com/...`: tire o `<organização>@`, senão o git não acha o token.

O token não vai no `.env.local`: fica no arquivo de credenciais do git do usuário `serpia`. Assim ele não aparece no log, na lista de processos nem no `.git/config` da cópia. O comando pede o token sem mostrar na tela e sem ir para o histórico:

```bash
sudo -iu serpia bash -c 'umask 077; read -rsp "Token do Azure DevOps: " T; echo; printf "https://pat:%s@dev.azure.com\n" "$T" > ~/.git-credentials'
```

```bash
sudo -iu serpia git config --global credential.helper store
```

Trocar o token (quando vencer): rode os dois comandos de novo com o token novo.

## 6. Serviços, permissões de reinício e nginx

```bash
sudo install -m 644 /var/www/webchat/deploy/webchat-web.service /var/www/serpia/deploy/serpia-web.service /var/www/serpia/deploy/serpia-projeto.service /var/www/serpia/deploy/serpia-projeto.timer /etc/systemd/system/
```

```bash
sudo install -m 440 /var/www/webchat/deploy/sudoers/webchat-deploy /var/www/serpia/deploy/sudoers/serpia-deploy /etc/sudoers.d/
```

```bash
sudo visudo -c
```

```bash
sudo systemctl daemon-reload
```

```bash
sudo systemctl enable webchat-web serpia-web
```

```bash
sudo install -m 644 /var/www/webchat/deploy/nginx/webchat.sidim.com.br.conf /etc/nginx/sites-available/webchat.sidim.com.br
```

```bash
sudo ln -s /etc/nginx/sites-available/webchat.sidim.com.br /etc/nginx/sites-enabled/
```

```bash
sudo nginx -t
```

```bash
sudo systemctl reload nginx
```

```bash
sudo certbot --nginx -d webchat.sidim.com.br
```

O certbot acrescenta o HTTPS e o redirecionamento ao site e renova sozinho, como no SINC e no ReportS. Até o primeiro deploy do webchat, o site responde 502.

## 7. Código do SERP e primeiro deploy do SERPIA

```bash
sudo systemctl start serpia-projeto
```

```bash
journalctl -u serpia-projeto -n 20
```

A última linha diz "Projeto sincronizado em /var/lib/serpia/projeto (commit …)". "Authentication failed" ou "could not read Password": confira o token (passo 5) e a URL sem o `<organização>@`. Depois:

```bash
sudo systemctl enable --now serpia-projeto.timer
```

```bash
sudo -iu serpia /var/www/serpia/bin/deploy
```

O deploy termina em "deploy finalizado" depois de conferir a saúde, que o SERPIA escuta só em `127.0.0.1` e que só o `/api/chat` com a credencial responde. A primeira indexação do código do SERP pode levar alguns minutos. Anote a memória antes e depois (`free -h`; `systemctl status serpia-web` mostra a do SERPIA): ele divide o servidor com o SINC, o ReportS e o PostgreSQL (ADR-012).

## 8. Primeiro deploy do webchat

```bash
sudo -iu webchat /var/www/webchat/bin/deploy
```

O deploy compila numa pasta nova e roda `--preparar` antes de trocar a que está no ar:
- confere a configuração;
- confere a plataforma: tabelas, colunas e a gravação do catálogo;
- aplica as migrações do `webchat_production`;
- grava o catálogo de permissões `webchat.*`.

Se algo faltar, ele para com a mensagem e o serviço não muda. Depois de reiniciar, confere a saúde (banco e plataforma `ok`) e que o webchat escuta só em `127.0.0.1`.

## 9. SINC

No ambiente do serviço `sinc-web` (onde ficam os outros segredos do SINC):

```
WEBCHAT_URL=https://webchat.sidim.com.br
WEBCHAT_PASSE_SECRET=<o mesmo segredo do passe>
```

Reinicie o `sinc-web`. No SINC Admin:
- Papéis: marque "Webchat (Sidinho)" (`webchat.conversas`) nos papéis de quem acompanha as conversas.
- Configurações > Sidinho: ligue o SERP e libere só o cliente do piloto.

## 10. Conferência

```bash
curl -s https://webchat.sidim.com.br/api/v1/saude
```

Esperado: `"status":"ok"`, `"plataforma":"ok"` e o `serp` com `"configurada":true` e `"simulada":false`.

```bash
sudo ss -ltnp | grep -E ':(3200|3300) '
```

Esperado: os dois só em `127.0.0.1`.

- `https://webchat.sidim.com.br/conversas` leva ao login; entre com um usuário do SINC que tenha a permissão. Se a página de login der erro 500 e o log do `webchat-web` falar em "antiforgery" e "not an SSL request", o serviço está sem `Environment=ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (está em `deploy/webchat-web.service`): copie o serviço de novo, `sudo systemctl daemon-reload` e `sudo systemctl restart webchat-web`.
- No SERP do cliente liberado, a bolinha aparece; uma pergunta recebe resposta e a conversa aparece na administração, com o caminho da IA.
- No SERP de outro cliente, a bolinha não aparece.
- Na manhã seguinte: `ls /var/backups/sinc/db | grep webchat_production` mostra o backup da noite.

## Cada publicação

Quando mais de um muda, nesta ordem: SINC, SERPIA, webchat.

```bash
sudo -iu serpia /var/www/serpia/bin/deploy
```

```bash
sudo -iu webchat /var/www/webchat/bin/deploy
```

- Voltar à publicação anterior: `sudo -iu webchat /var/www/webchat/bin/voltar` (ou `/var/www/serpia/bin/voltar`). As migrações do webchat não voltam: são aditivas, e a versão anterior funciona com elas.
- Mudou um arquivo de `deploy/` (serviço, timer, sudoers, nginx): copie de novo como no passo 6, `sudo systemctl daemon-reload` e reinicie o serviço.
- Trocou um segredo: edite o `.env.local` e reinicie (`sudo systemctl restart webchat-web` ou `serpia-web`). O segredo do passe muda nos dois lados ao mesmo tempo (webchat e SINC); a credencial, no webchat e no SERPIA.
- Desligar o Sidinho:
  - para todos: `Chat__Ativo='false'` no `.env.local` do webchat e reiniciar;
  - para um cliente: o SINC Admin.
- Logs: `journalctl -u webchat-web`, `journalctl -u serpia-web`, `journalctl -u serpia-projeto`. Nenhum deles tem o texto das conversas.
