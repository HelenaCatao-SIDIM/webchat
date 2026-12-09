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

O SERPIA pode rodar em outro servidor (QA-001); o webchat só muda o endereço.

## Stack

| Camada | Tecnologia | ADR |
|---|---|---|
| Serviço | .NET 8, C# 12, ASP.NET Core, API em `/api/v1`, erros em ProblemDetails | ADR-001, ADR-002 |
| Banco | PostgreSQL (`webchat_production`), Entity Framework Core 8 + Npgsql | ADR-002, ADR-009 |
| Plataforma | Banco `plataforma` (do SINC), lido por um segundo contexto do EF, sem migrações | ADR-003 |
| Administração | Razor Pages, login próprio com usuários da plataforma, cookie de sessão | ADR-002, ADR-003 |
| Janela do cliente | Página estática com JavaScript simples, num quadro dentro do Shadow DOM do painel | ADR-002, ADR-005 |
| Bolinha | `sinc.js` do SINC (React no Shadow DOM) | ADR-005, ADR-008 |
| Identidade de quem usa o ERP | Passe do chat (JWT HS256, segredo próprio), emitido pelo SINC | ADR-004 |
| Trabalho em segundo plano | Trabalhador do próprio serviço, fila no banco | ADR-006 |
| IA | Uma por sistema, contrato único; SERP → SERPIA | ADR-007 |
| Testes | xUnit, IA simulada | ADR-002 |
| Servidor | Linux, systemd (`webchat-web`, `127.0.0.1:3200`), nginx, Let's Encrypt | ADR-010 |

## Módulos e fronteiras

| Módulo | Faz | Não faz |
|---|---|---|
| Passe | Confere o passe, a chave geral e se o sistema tem IA (RN-BO-02, RN-IA-01) | Emitir passe (é do SINC) |
| Conversas | Abre, retoma, encerra; grava mensagens e eventos; limites (capítulo 5) | Chamar a IA na requisição |
| Trabalhador da IA | Pega perguntas pendentes, chama a IA, grava resposta ou falha (ADR-006) | Decidir o texto de encaminhamento (é das Conversas) |
| Clientes de IA | Um por sistema, no contrato do ADR-007 | Guardar estado |
| Plataforma | Lê usuários, papéis, permissões e nomes; grava o catálogo de permissões do webchat (ADR-003) | Criar ou alterar tabelas da plataforma |
| Administração | Login, lista, indicadores, detalhe com o caminho da IA (capítulo 7) | Editar conversas |
| Janela | Interface do cliente (capítulo 5) | Guardar o passe fora da memória |

Construído fora deste repositório:
- **SINC**: liberação por sistema e cliente e posição da bolinha no Admin; o Sidinho liberado na resposta de uma consulta que o painel já faz ao abrir; rota que emite o passe; bolinha, X, balão do erro e quadro no `sinc.js`; segredo do passe; migração da plataforma aceitando o produto `webchat`; `PermissoesDoWebchatNaPlataforma`. Cada entrega atualiza a documentação do SINC.
- **SERPIA**: as mudanças do ADR-007.

## Persistência e dados

- Banco `webchat_production`: conversas, mensagens e eventos (Especificação 3, ADR-009). Migrações do EF aditivas em produção; backup antes de migração arriscada, como no SINC.
- Eventos só recebem inclusões. Índices de eventos por conversa e por tipo e horário.
- Banco em UTC; tela no horário de Brasília.
- Nenhuma chave estrangeira cruza para a plataforma: sistema, `tenant_id` e `external_user_id` são valores simples.
- O resultado completo da IA (diagnóstico, passos, métricas) fica com a resposta, em JSON.

## Identidade e acesso

| Quem | Como entra | O que pode | ADR |
|---|---|---|---|
| Pessoa no ERP | Passe do chat no cabeçalho `Authorization` | Só a própria conversa (RN-CV-01) | ADR-004 |
| Usuário da SIDIM | E-mail e senha da plataforma; cookie do webchat | O que as permissões `webchat.*` dão (RN-AD-02) | ADR-003 |
| Webchat → IA | Credencial por sistema, no cabeçalho | Perguntar | ADR-007 |
| Webchat → plataforma | Usuário de banco `webchat`, permissões aplicadas pelo SINC | Ler cadastros; gravar o próprio catálogo | ADR-003 |

## Consistência, eventos e jobs

- Pergunta gravada e respondida na hora (202); a IA é chamada pelo trabalhador (ADR-006).
- Uma pergunta pendente por conversa; chave de envio única por conversa.
- Pendente há mais que o tempo limite, ao iniciar o serviço, vira falha.
- Encerramento por inatividade (RN-CV-11) pode ser feito na abertura da janela ou por uma rotina do trabalhador; o resultado visível é o mesmo.

## Disponibilidade e recuperação

- Webchat fora do ar não afeta o SINC nem o ERP: a bolinha mostra o texto de indisponível (RN-BO-08).
- IA fora do ar: a pergunta falha e a pessoa tenta de novo (RN-CV-09).
- Chave geral desliga tudo na hora (RN-BO-02); a liberação no SINC desliga por sistema e cliente (RN-BO-01).
- Backup pela rotina noturna do servidor (ADR-010). Não há homologação (SINC QA-004): o piloto roda em produção com a liberação de um cliente só.

## Observabilidade

- Log sem o conteúdo das conversas: nunca o texto, a pergunta enviada à IA nem a resposta (ADR-002). Registra duração, situação e tamanho.
- A consulta curta da janela (ADR-006) não entra no log de aplicação, para não encher o log.
- Rota `GET /api/v1/saude` com a situação do banco e das IAs, sem dados de conversa.
- Métricas do piloto vêm dos eventos, na administração (RN-AD-04).

## Arquivos e API

Rotas planejadas (o contrato exato é fechado no M1 e registrado aqui):

| Quem chama | Autenticação | Rotas |
|---|---|---|
| Janela | Passe do chat | `GET /api/v1/conversa` (a aberta, com mensagens); `POST /api/v1/conversa/mensagens` (pergunta; 202); `POST /api/v1/conversa/mensagens/{id}/avaliacao`; `POST /api/v1/conversa/nova` |
| Monitoramento | Nenhuma | `GET /api/v1/saude` |
| Equipe da SIDIM | Cookie do webchat | Páginas da administração (Razor Pages) |
| SINC (rota do SINC) | Token do painel | `POST /api/v1/chat/passe` no SINC (ADR-004) |

Erros da API em ProblemDetails, com mensagem em português que diz o que fazer.

## Frontend

- Janela: página `/janela`, JavaScript simples sem framework, só recursos do Safari anterior à 16.4; texto simples na conversa (RN-CV-06); tema claro e escuro do painel (RN-CV-13); sem cookie.
- Administração: Razor Pages, com as cores e fontes do painel do SINC.
- Bolinha: no `sinc.js` (SINC), sem dependências novas; medir o tamanho do `sinc.js` antes e depois (`npm run build:panel` no SINC).

## Implantação e ambientes

- Produção no servidor do SINC, no modelo do ReportS (ADR-010): usuário `webchat`, `/var/www/webchat`, serviço `webchat-web` em `127.0.0.1:3200`, nginx em `webchat.sidim.com.br`, Let's Encrypt, banco `webchat_production`.
- Desenvolvimento: `dotnet run`, PostgreSQL local com os bancos `webchat_development` e `plataforma_development` (criada pelas migrações do SINC), IA simulada ou SERPIA local.
- Ordem de publicação quando os dois mudam: SINC primeiro (permissões na plataforma), depois o webchat.

## Status dos tópicos

| Tópico | Situação | Referência |
|---|---|---|
| Serviço próprio | Decidido | ADR-001 |
| Stack e banco | Decidido | ADR-002 |
| Usuários e permissões | Decidido | ADR-003 |
| Identidade de quem usa o ERP | Decidido | ADR-004 |
| Bolinha e janela | Decidido | ADR-005 |
| Fila e consulta curta | Decidido | ADR-006 |
| Contrato com as IAs | Decidido | ADR-007 |
| Abertura no erro | Decidido; regras do SERP a definir | ADR-008, QA-002 |
| Modelo de dados | Decidido | ADR-009 |
| Implantação | Decidido para o webchat; SERPIA a definir | ADR-010, QA-001 |
| Privacidade e LGPD | Fora do piloto | QA-005 |
| Atendimento humano em tempo real | Fase 2 | QA-006 |
